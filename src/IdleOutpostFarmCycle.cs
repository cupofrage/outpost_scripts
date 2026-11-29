using System;
using System.Drawing;
using System.Linq;
using Frame = IdleOutpostInteraction.Frame;
using Bed = IdleOutpostBeds.Bed;
using BedState = IdleOutpostBeds.State;
using FarmState = IdleOutpostFarm.FarmState;

internal sealed class IdleOutpostFarmCycle
{
    private const int SkipsPerCycle = 4;
    private const int MaximumSkips = 96;
    private const int MaximumBedActions = 160;
    private readonly IdleOutpostWindow window;
    private readonly IdleOutpostInteraction ui;
    private readonly IdleOutpostFarm farm;
    private int planted;
    private int harvestClicks;
    private int rewardClaims;

    internal IdleOutpostFarmCycle(IdleOutpostWindow window, IdleOutpostInteraction ui, IdleOutpostFarm farm)
    {
        this.window = window;
        this.ui = ui;
        this.farm = farm;
    }

    internal string Run()
    {
        FarmState state;
        using (Frame initial = ui.WaitFor("Ферма", OnFarm))
            state = farm.Classify(initial.Image).State;
        if (state == FarmState.Night)
            return "На ферме уже ночь. Перемоток не было.";

        bool resumeGrowth = PrepareBeds();
        ClaimHarvestReward();
        int skips = 0;
        int cycles = 0;
        while (skips < MaximumSkips)
        {
            int lapSkips = 0;
            for (int i = 0; i < SkipsPerCycle; i++)
            {
                if (resumeGrowth && AllBedsAreRipe())
                    break;
                bool advanced;
                state = IdleOutpostFarmRoutine.SkipQuarterHour(window, farm, out advanced);
                if (advanced)
                {
                    skips++;
                    lapSkips++;
                }
                if (state != FarmState.DayAvailable)
                    break;
            }

            bool harvestDue = lapSkips == SkipsPerCycle || (resumeGrowth && AllBedsAreRipe());
            if (harvestDue)
            {
                if (WaitForRipeBeds())
                {
                    PrepareBeds();
                    ClaimHarvestReward();
                    cycles++;
                }
                resumeGrowth = false;
            }

            if (state == FarmState.Night)
                return Summary("На ферме наступила ночь.", cycles, skips);
            if (state == FarmState.Unavailable)
                return Summary("Кнопка перемотки на ферме недоступна.", cycles, skips);
        }
        return Summary("Достигнут лимит перемоток за один запуск.", cycles, skips);
    }

    private bool OnFarm(Frame frame)
    {
        return frame.Has("farm-header", 0.86) && farm.Classify(frame.Image).State != FarmState.Unknown;
    }

    private static bool BedsAreKnown(Bed[] beds)
    {
        return beds.Length > 0 && beds.Any(b => b.Status != BedState.Locked) &&
            beds.All(b => b.Status != BedState.Unknown);
    }

    private bool AllBedsAreRipe()
    {
        using (Frame frame = ui.Capture())
            return OnFarm(frame) && AllBedsAreRipe(IdleOutpostBeds.Inspect(frame.Image));
    }

    private static bool AllBedsAreRipe(Bed[] beds)
    {
        return BedsAreKnown(beds) && beds.All(b => b.Status == BedState.Locked || b.Status == BedState.Ripe);
    }

    private bool WaitForRipeBeds()
    {
        using (Frame settled = ui.WaitFor("Созревшие грядки после перемотки", frame =>
        {
            if (!OnFarm(frame))
                return false;
            if (farm.Classify(frame.Image).State == FarmState.Night)
                return true;
            Bed[] beds = IdleOutpostBeds.Inspect(frame.Image);
            return AllBedsAreRipe(beds);
        }))
            return AllBedsAreRipe(IdleOutpostBeds.Inspect(settled.Image));
    }

    private bool PrepareBeds()
    {
        bool existingGrowth = false;
        for (int attempt = 0; attempt < MaximumBedActions; attempt++)
        {
            Bed selected;
            bool harvest;
            using (Frame frame = ui.WaitFor("Состояние всех грядок", f => OnFarm(f) &&
                BedsAreKnown(IdleOutpostBeds.Inspect(f.Image))))
            {
                Bed[] beds = IdleOutpostBeds.Inspect(frame.Image);
                if (attempt == 0)
                    existingGrowth = beds.Any(b => b.Status == BedState.Growing || b.Status == BedState.Seeded);
                int index = Array.FindIndex(beds, bed => bed.Status == BedState.Ripe);
                harvest = index >= 0;
                if (!harvest)
                    index = Array.FindIndex(beds, bed => bed.Status == BedState.Empty);
                if (index < 0)
                    return existingGrowth;

                selected = beds[index];
                ui.Tap(frame, harvest ? "Собрать урожай с грядки" : "Посадить семечко", selected.Point);
            }

            string confirmation = harvest ? "Урожай на грядке уменьшился" : "Семечко посажено";
            using (ui.WaitFor(confirmation, frame => BedChanged(frame, selected, harvest), 7)) { }
            if (harvest)
                harvestClicks++;
            else
                planted++;
        }
        throw new InvalidOperationException("Достигнут предел действий с грядками за один проход.");
    }

    private bool BedChanged(Frame frame, Bed selected, bool harvest)
    {
        if (!OnFarm(frame))
            return false;
        foreach (Bed after in IdleOutpostBeds.Inspect(frame.Image))
        {
            if (after.Id != selected.Id)
                continue;
            if (!harvest)
                return after.Status == BedState.Seeded || after.Status == BedState.Growing || after.Status == BedState.Ripe;
            return after.Status == BedState.Empty || (after.Status == BedState.Ripe &&
                IdleOutpostBeds.CropCountChanged(selected.CropCountSignature, after.CropCountSignature));
        }
        return false;
    }

    private void ClaimHarvestReward()
    {
        using (Frame screen = ui.WaitFor("Ферма и награда за урожай", OnFarm))
        {
            IdleOutpostVisual.Match claim = screen.Match("farm-collect");
            if (!claim.Found)
                return;

            Rectangle button = claim.Bounds;
            ui.Tap(screen, "Забрать награду над грядками", new Point(button.X + button.Width / 2,
                button.Y + button.Height / 2));
        }

        using (Frame result = ui.WaitFor("Начисление награды за урожай", frame =>
            RewardDialog(frame) || (OnFarm(frame) && !frame.Has("farm-collect"))))
        {
            if (RewardDialog(result))
                ui.Tap(result, "Закрыть начисленную награду", 446, 1257);
        }
        using (ui.WaitFor("Ферма после получения награды", OnFarm)) { }
        rewardClaims++;
    }

    private static bool RewardDialog(Frame frame)
    {
        return frame.Has("farm-reward-title") && frame.Has("farm-reward-ok");
    }

    private string Summary(string reason, int cycles, int skips)
    {
        return String.Format("{0}\nЦиклы выращивания — {1}\nНажатия перемотки — {2}\n" +
            "Нажатия сбора — {3}\nПосаженные семечки — {4}\nНаграды с верхней кнопки — {5}",
            reason, cycles, skips, harvestClicks, planted, rewardClaims);
    }
}
