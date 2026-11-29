using System;
using System.Drawing;
using Frame = IdleOutpostInteraction.Frame;

internal static class IdleOutpostDailyPets
{
    private const int MaxDraws = 3;
    private static readonly Rectangle TicketCount = new Rectangle(278, 899, 65, 36);

    internal enum DrawerState { Unknown, Available, Cooldown }

    internal static void AddAnchors(IdleOutpostAnchors anchor)
    {
        anchor.Add("daily-pets-battle-tab", "demo-1795949541759", 266, 783, 48, 51);
        anchor.Add("daily-pets-battle-loot", "demo-1795949541759", 377, 1243, 139, 37);
        anchor.Add("daily-pets-inventory-title", "demo-1795949543073", 356, 171, 177, 49);
        anchor.Add("daily-pets-inventory-more", "demo-1795949543073", 333, 1262, 226, 41);
        anchor.Add("daily-pets-inventory-back", "demo-1795949543073", 89, 1234, 56, 86);
        anchor.Add("daily-pets-draw-title", "demo-1795949550531", 269, 215, 351, 44);
        anchor.Add("daily-pets-draw-button", "demo-1795949550531", 188, 862, 165, 38);
        anchor.Add("daily-pets-draw-ticket", "demo-1795949550531", 219, 898, 52, 38);
        anchor.Add("daily-pets-draw-close", "demo-1795949584955", 697, 205, 51, 60);
        anchor.Add("daily-pets-draw-clock", "demo-1795949584955", 214, 876, 46, 41);
        anchor.Add("daily-pets-draw-gray", "demo-1795949584955", 357, 910, 25, 20);
    }

    internal static void Run(IdleOutpostWindow window, IdleOutpostInteraction ui, Action<string> report)
    {
        IdleOutpostPetCards cards = new IdleOutpostPetCards();
        using (Frame battle = ui.WaitFor("бой с вкладкой питомцев", IsBattle))
            ui.Tap(battle, "Открыть питомцев", 291, 802);

        using (Frame inventory = ui.WaitFor("инвентарь питомцев", IsInventory))
            ui.Tap(inventory, "Открыть розыгрыш питомца", 447, 1280);

        bool[] previousCount = null;
        for (int draw = 0; draw <= MaxDraws; draw++)
        {
            string expected = previousCount == null
                ? "окно розыгрыша питомца"
                : "окно розыгрыша питомца с обновлённым счётчиком";
            using (Frame drawer = ui.WaitFor(expected, f => CanProceed(f, previousCount)))
            {
                if (InspectDrawer(drawer) == DrawerState.Cooldown)
                {
                    report("Дневные попытки розыгрыша питомца исчерпаны.");
                    ui.Tap(drawer, "Закрыть окно розыгрыша питомца", 722, 233);
                    break;
                }
                if (draw == MaxDraws)
                    throw new InvalidOperationException("После трёх розыгрышей игра ещё показывает активную дневную кнопку.");

                previousCount = ReadTicketCount(drawer);
                ui.Tap(drawer, "Начать дневной розыгрыш питомца", 288, 875);
            }

            int confirmations = cards.Run(window);
            report(String.Format("Зелёная галочка на карточках питомцев нажата {0} раз.", confirmations));
            // The result screen has no verified next button. The next iteration waits for the draw window itself.
        }

        using (Frame inventory = ui.WaitFor("инвентарь питомцев", IsInventory))
            ui.Tap(inventory, "Вернуться на боевой экран", 114, 1273);
        using (ui.WaitFor("боевой экран", IsBattle)) { }
    }

    private static bool CanProceed(Frame frame, bool[] previousCount)
    {
        DrawerState state = InspectDrawer(frame);
        if (state != DrawerState.Available)
            return state == DrawerState.Cooldown;
        bool[] current = ReadTicketCount(frame);
        return current != null && (previousCount == null || TicketCountChanged(previousCount, current));
    }

    internal static bool IsBattle(Frame frame)
    {
        return frame.Has("daily-pets-battle-tab", 0.84) && frame.Has("daily-pets-battle-loot", 0.84);
    }

    internal static bool IsInventory(Frame frame)
    {
        return frame.Has("daily-pets-inventory-title", 0.85) && frame.Has("daily-pets-inventory-more", 0.84) &&
            frame.Has("daily-pets-inventory-back", 0.85);
    }

    internal static DrawerState InspectDrawer(Frame frame)
    {
        if (!frame.Has("daily-pets-draw-title", 0.86) || !frame.Has("daily-pets-draw-close", 0.86))
            return DrawerState.Unknown;
        if (frame.Has("daily-pets-draw-clock", 0.86) && frame.Has("daily-pets-draw-gray", 0.92))
            return DrawerState.Cooldown;
        if (frame.Has("daily-pets-draw-button", 0.84) && frame.Has("daily-pets-draw-ticket", 0.81))
            return DrawerState.Available;
        return DrawerState.Unknown;
    }

    internal static bool[] ReadTicketCount(Frame frame)
    {
        return ReadTicketCount(frame, TicketCount);
    }

    internal static bool[] ReadTicketCount(Frame frame, Rectangle area)
    {
        bool[] ink = new bool[area.Width * area.Height];
        int marked = 0;
        int index = 0;
        for (int y = area.Top; y < area.Bottom; y++)
        {
            for (int x = area.Left; x < area.Right; x++)
            {
                Point point = frame.Scale(x, y);
                Color sample = frame.Image.GetPixel(point.X, point.Y);
                bool light = sample.R >= 180 && sample.G >= 173 && sample.B >= 160 && sample.R - sample.B <= 40;
                ink[index++] = light;
                if (light)
                    marked++;
            }
        }

        return marked >= 100 && marked <= 650 ? ink : null;
    }

    internal static bool TicketCountChanged(bool[] before, bool[] after)
    {
        int differences = 0;
        for (int i = 0; i < before.Length; i++)
        {
            if (before[i] != after[i] && ++differences >= 28)
                return true;
        }
        return false;
    }
}
