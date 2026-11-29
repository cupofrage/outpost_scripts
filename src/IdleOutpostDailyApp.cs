using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using Frame = IdleOutpostInteraction.Frame;

internal static class IdleOutpostDailyApp
{
    private const string Title = "Idle Outpost — ежедневный проход";

    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length == 2 && args[0] == "--self-test")
            return VerifyReferences(args[1]);

        using (Mutex active = new Mutex(false, @"Local\IdleOutpostFarm.rockbite.zombieoutpost"))
        {
            bool ownsMutex;
            try
            {
                ownsMutex = active.WaitOne(0);
            }
            catch (AbandonedMutexException)
            {
                ownsMutex = true;
            }
            if (!ownsMutex)
            {
                Show("Игровой сценарий уже запущен.", MessageBoxIcon.Information);
                return 1;
            }

            string stage = "Подключение к игре";
            string lastAction = "";
            try
            {
                IdleOutpostWindow.EnablePerMonitorDpi();
                IdleOutpostWindow window = IdleOutpostWindow.AttachToRunningGame();
                List<string> summary = new List<string>();
                IdleOutpostInteraction ui = new IdleOutpostInteraction(window, CreateDailyAnchors(), message => lastAction = message);
                IdleOutpostDaily route = new IdleOutpostDaily(ui, summary.Add);
                route.NormalizeRunningGame();

                stage = "Магазин и VIP";
                route.RunVip();

                stage = "Ключи режимов";
                IdleOutpostDailyKeys.Run(ui, summary.Add);

                stage = "Книжный шкаф и Святилище";
                route.RunBooks();

                stage = "Ферма";
                IdleOutpostFarm farm = IdleOutpostFarmApp.CreateFarm();
                IdleOutpostInteraction farmUi = new IdleOutpostInteraction(window, IdleOutpostFarmApp.CreateAnchors(), message => lastAction = message);
                IdleOutpostFarmApp.OpenFarm(farmUi, farm);
                summary.Add(new IdleOutpostFarmCycle(window, farmUi, farm).Run());
                using (Frame farmScreen = farmUi.WaitFor("Выход с фермы", f =>
                    IdleOutpostFarmApp.OnFarm(f, farm) && f.Has("farm-return")))
                {
                    farmUi.Tap(farmScreen, "Вернуться с фермы на главную", 136, 1291);
                }

                stage = "Боевые награды";
                route.EnterBattle();

                stage = "Тактический сундук";
                route.RunTactics();

                stage = "Розыгрыш питомцев";
                IdleOutpostDailyPets.Run(window, ui, summary.Add);
                route.ReturnHomeFromBattle();

                Show("Ежедневный проход завершён.\n\n" + string.Join("\n", summary), MessageBoxIcon.Information);
                return 0;
            }
            catch (OperationCanceledException error)
            {
                Show(error.Message, MessageBoxIcon.Information);
                return 2;
            }
            catch (Exception error)
            {
                Show(stage + "\n" + (lastAction.Length == 0 ? "" : lastAction + "\n") + error.Message, MessageBoxIcon.Warning);
                return 1;
            }
            finally
            {
                active.ReleaseMutex();
            }
        }
    }

    private static IdleOutpostAnchors CreateDailyAnchors()
    {
        IdleOutpostAnchors anchors = new IdleOutpostAnchors();
        IdleOutpostDaily.AddAnchors(anchors);
        IdleOutpostDailyKeys.AddAnchors(anchors);
        IdleOutpostDailyPets.AddAnchors(anchors);
        return anchors;
    }

    private static int VerifyReferences(string referenceFolder)
    {
        IdleOutpostAnchors anchors = CreateDailyAnchors();
        IdleOutpostFarm farm = IdleOutpostFarmApp.CreateFarm();
        IdleOutpostAnchors farmAnchors = IdleOutpostFarmApp.CreateAnchors();
        IdleOutpostPetCards cards = new IdleOutpostPetCards();
        using (Frame home = ReadFrame(referenceFolder, "post-demo-home-verified", anchors))
        using (Frame battle = ReadFrame(referenceFolder, "demo-1795949541759", anchors))
        using (Frame shrine = ReadFrame(referenceFolder, "post-demo-shrine", anchors))
        using (Frame vip = ReadFrame(referenceFolder, "post-demo-vip-cooldown", anchors))
        using (Frame night = ReadFrame(referenceFolder, "post-demo-farm-night", farmAnchors))
        using (Frame draft = ReadFrame(referenceFolder, "demo-1795949565452", anchors))
        {
            bool passed = IdleOutpostDaily.Home(home) && IdleOutpostDaily.Battle(battle) &&
                !IdleOutpostDaily.Home(battle) && shrine.Has("shrine-title") && shrine.Has("shrine-wait") &&
                vip.Has("vip-title") && vip.Has("vip-left-wait") && vip.Has("vip-right-wait") &&
                IdleOutpostFarmApp.OnFarm(night, farm) && night.Has("farm-return") &&
                cards.Inspect(draft.Image).State == IdleOutpostPetCards.CardState.Confirm;
            return passed ? 0 : 1;
        }
    }

    private static Frame ReadFrame(string folder, string stem, IdleOutpostAnchors anchors)
    {
        return new Frame(new Bitmap(Path.Combine(folder, stem + ".jpg")), Rectangle.Empty, anchors);
    }

    private static void Show(string message, MessageBoxIcon icon)
    {
        MessageBox.Show(message, Title, MessageBoxButtons.OK, icon);
    }
}
