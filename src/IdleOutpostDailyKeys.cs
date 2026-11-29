using System;
using System.Drawing;
using Frame = IdleOutpostInteraction.Frame;

internal static class IdleOutpostDailyKeys
{
    private static readonly Mode[] Modes = {
        new Mode("Бесконечное кладбище", "cemetery"),
        new Mode("Забег питомцев", "pets"),
        new Mode("Охота за прибылью", "profit"),
        new Mode("Задание в библиотеке", "library")
    };

    private const int MaximumClaimsPerMode = 3;
    private const int CounterWidth = 19;
    private const int CounterHeight = 25;

    private sealed class Mode
    {
        internal readonly string Label;
        internal readonly string Card;
        internal readonly string Title;
        internal readonly string Key;

        internal Mode(string label, string key)
        {
            Label = label;
            Card = "keys-card-" + key;
            Title = "keys-title-" + key;
            Key = "keys-icon-" + key;
        }
    }

    internal static void AddAnchors(IdleOutpostAnchors anchor)
    {
        anchor.Add("keys-home-trade", "post-demo-home-verified", 245, 1004, 86, 43);
        anchor.Add("keys-home-battle", "post-demo-home-verified", 553, 1004, 108, 43);
        anchor.Add("keys-home-modes", "post-demo-home-verified", 107, 1267, 52, 50);
        anchor.Add("keys-menu", "post-demo-modes-upper", 238, 190, 257, 38);
        anchor.Add("keys-menu-home", "post-demo-modes-upper", 450, 1265, 57, 54);
        anchor.Add("keys-card-cemetery", "post-demo-modes-upper", 238, 282, 413, 38);
        anchor.Add("keys-card-pets", "post-demo-modes-upper", 302, 537, 286, 38);
        anchor.Add("keys-card-profit", "post-demo-modes-upper", 272, 795, 346, 42);
        anchor.Add("keys-card-library", "post-demo-modes-upper", 258, 1051, 372, 42);
        anchor.Add("keys-title-cemetery", "post-demo-cemetery", 232, 211, 418, 38);
        anchor.Add("keys-title-pets", "post-demo-pets-run", 251, 185, 386, 54);
        anchor.Add("keys-title-profit", "post-demo-profit", 209, 181, 473, 51);
        anchor.Add("keys-title-library", "post-demo-library-active", 181, 156, 530, 51);
        anchor.Add("keys-icon-cemetery", "post-demo-cemetery", 469, 50, 39, 32);
        anchor.Add("keys-icon-pets", "post-demo-pets-run", 469, 50, 39, 32);
        anchor.Add("keys-icon-profit", "post-demo-profit", 469, 50, 39, 32);
        anchor.Add("keys-icon-library", "post-demo-library-active", 469, 50, 39, 32);
        anchor.Add("keys-claim", "post-demo-library-active", 392, 1133, 109, 34);
        anchor.Add("keys-cost-one", "post-demo-library-active", 452, 1169, 20, 28);
        anchor.Add("keys-cost-zero", "post-demo-profit", 438, 1169, 45, 27);
        anchor.Add("keys-hud-zero", "post-demo-profit", 541, 64, 15, 21);
        anchor.Add("keys-back", "post-demo-profit", 102, 1251, 26, 50);
        anchor.Add("keys-rewards", "post-demo-trade-reward", 351, 167, 190, 55);
        anchor.Add("keys-rewards-ok", "post-demo-trade-reward", 368, 1235, 159, 54);
    }

    internal static void Run(IdleOutpostInteraction ui, Action<string> report)
    {
        using (Frame home = ui.WaitFor("Главная страница и вкладка режимов", IsHome))
            ui.Tap(home, "Открыть игровые режимы", 132, 1293);

        foreach (Mode mode in Modes)
        {
            try
            {
                OpenMode(ui, mode);
                int claimed = ClaimKeys(ui, mode);
                report(String.Format("{0} — использовано бесплатных ключей {1}.", mode.Label, claimed));
                using (Frame modeScreen = ui.WaitFor(mode.Label, f => InMode(f, mode) && f.Has("keys-back")))
                    ui.Tap(modeScreen, "Вернуться к списку режимов", 116, 1277);
            }
            catch (InvalidOperationException error)
            {
                throw new InvalidOperationException("Остановлено в разделе «" + mode.Label + "». " + error.Message, error);
            }
        }

        using (Frame menu = ui.WaitFor("Список режимов и кнопка главной", f => InMenu(f) && f.Has("keys-menu-home")))
            ui.Tap(menu, "Вернуться на главную", 479, 1294);
        using (ui.WaitFor("Главная страница", IsHome)) { }
    }

    private static bool IsHome(Frame frame)
    {
        return frame.Has("keys-home-trade") && frame.Has("keys-home-battle") && frame.Has("keys-home-modes");
    }

    private static bool InMenu(Frame frame)
    {
        return frame.Has("keys-menu", 0.90);
    }

    private static bool InMode(Frame frame, Mode mode)
    {
        return frame.Has(mode.Title, 0.88) && frame.Has(mode.Key, 0.86);
    }

    private static void OpenMode(IdleOutpostInteraction ui, Mode mode)
    {
        for (int attempt = 0; attempt < 3; attempt++)
        {
            using (Frame menu = ui.WaitFor("Список игровых режимов", InMenu))
            {
                IdleOutpostVisual.Match match = menu.Match(mode.Card, 0.90);
                if (!match.Found)
                    match = menu.FindAlongY(mode.Card, 256, 1132, 0.90);
                if (match.Found)
                {
                    Rectangle label = match.Bounds;
                    ui.Tap(menu, "Открыть «" + mode.Label + "»", new Point(label.X + label.Width / 2, label.Y + label.Height / 2));
                    return;
                }

                if (attempt < 2)
                {
                    bool fromTop = attempt == 0 && mode == Modes[3];
                    ui.Drag(menu, "Прокрутить список игровых режимов", 392, fromTop ? 1017 : 405,
                        fromTop ? 410 : 1017);
                }
            }
        }
        throw new InvalidOperationException("Карточка режима не найдена.");
    }

    private static int ClaimKeys(IdleOutpostInteraction ui, Mode mode)
    {
        int claimed = 0;
        while (true)
        {
            bool[] before;
            using (Frame ready = ui.WaitFor("Доступные бесплатные ключи", f => InMode(f, mode)))
            {
                before = ReadKeyCount(ready);
                if (!HasWhiteDigit(before))
                    throw new InvalidOperationException("Счётчик ключей не распознан.");
                if (ready.Has("keys-hud-zero", 0.91) ||
                    (ready.Has("keys-claim", 0.91) && ready.Has("keys-cost-zero", 0.92)))
                    return claimed;
                if (!ready.Has("keys-claim", 0.91) || !ready.Has("keys-cost-one", 0.90) ||
                    CountButtonWhitePixels(ready) >= 95)
                    throw new InvalidOperationException("Кнопка получения за один бесплатный ключ не распознана.");
                if (claimed == MaximumClaimsPerMode)
                    throw new InvalidOperationException("Достигнут лимит из трёх бесплатных ключей за проход.");

                ui.Tap(ready, "Использовать один бесплатный ключ", 447, 1160);
            }

            ConfirmClaim(ui, mode, before);
            claimed++;
        }
    }

    private static void ConfirmClaim(IdleOutpostInteraction ui, Mode mode, bool[] before)
    {
        Func<Frame, bool> changed = f => InMode(f, mode) && KeyCountChanged(before, ReadKeyCount(f));
        using (Frame result = ui.WaitFor("Награда или новый остаток бесплатных ключей", f => changed(f) || InReward(f), 20))
        {
            if (changed(result))
                return;
            ui.Tap(result, "Закрыть подтверждённую награду", 446, 1257);
        }

        using (ui.WaitFor("Новый остаток бесплатных ключей", changed, 15)) { }
    }

    private static bool InReward(Frame frame)
    {
        return frame.Has("keys-rewards", 0.94) && frame.Has("keys-rewards-ok", 0.91);
    }

    private static bool[] ReadKeyCount(Frame frame)
    {
        bool[] digits = new bool[CounterWidth * CounterHeight];
        for (int row = 0; row < CounterHeight; row++)
        for (int col = 0; col < CounterWidth; col++)
        {
            Point point = frame.Scale(539 + col, 62 + row);
            digits[row * CounterWidth + col] = IsWhite(frame.Image.GetPixel(point.X, point.Y));
        }
        return digits;
    }

    private static int CountButtonWhitePixels(Frame frame)
    {
        int count = 0;
        for (int row = 1169; row < 1197; row++)
        for (int col = 436; col < 491; col++)
        {
            Point point = frame.Scale(col, row);
            if (IsWhite(frame.Image.GetPixel(point.X, point.Y)))
                count++;
        }
        return count;
    }

    private static bool HasWhiteDigit(bool[] digit)
    {
        int count = 0;
        foreach (bool white in digit)
            if (white && ++count >= 18)
                return true;
        return false;
    }

    private static bool KeyCountChanged(bool[] before, bool[] after)
    {
        if (!HasWhiteDigit(after))
            return false;

        const int minimumChange = 20;
        for (int offsetY = -2; offsetY <= 2; offsetY++)
        for (int offsetX = -2; offsetX <= 2; offsetX++)
        {
            int changed = 0;
            for (int row = 0; row < CounterHeight; row++)
            for (int col = 0; col < CounterWidth; col++)
            {
                int nextX = col + offsetX;
                int nextY = row + offsetY;
                bool shifted = nextX >= 0 && nextX < CounterWidth && nextY >= 0 && nextY < CounterHeight &&
                    after[nextY * CounterWidth + nextX];
                if (before[row * CounterWidth + col] != shifted)
                    changed++;
            }
            if (changed < minimumChange)
                return false;
        }
        return true;
    }

    private static bool IsWhite(Color pixel)
    {
        return pixel.R > 190 && pixel.G > 190 && pixel.B > 170 && Math.Abs(pixel.R - pixel.B) < 48;
    }
}
