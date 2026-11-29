using System;
using System.Drawing;
using System.Threading;
using Frame = IdleOutpostInteraction.Frame;

internal sealed class IdleOutpostDaily
{
    private readonly IdleOutpostInteraction ui;
    private readonly Action<string> report;

    internal IdleOutpostDaily(IdleOutpostInteraction interaction, Action<string> report)
    {
        ui = interaction;
        this.report = report;
    }

    internal static void AddAnchors(IdleOutpostAnchors anchor)
    {
        anchor.Add("home-trade", "post-demo-current", 245, 1004, 86, 43);
        anchor.Add("home-battle", "post-demo-current", 553, 1004, 108, 43);
        anchor.Add("home-store", "post-demo-current", 725, 1278, 61, 47);
        anchor.Add("shop-selected", "post-demo-vip-card", 699, 1278, 54, 49);
        anchor.Add("shop-special", "post-demo-special-tab", 181, 1137, 162, 55);
        anchor.Add("shop-gift", "post-demo-store", 113, 1140, 44, 48);
        anchor.Add("vip-card", "post-demo-vip-card", 334, 750, 220, 49);
        anchor.Add("vip-open", "post-demo-vip-card", 593, 968, 184, 45);
        anchor.Add("vip-title", "post-demo-vip-cooldown", 308, 541, 277, 48);
        anchor.Add("vip-left-wait", "post-demo-vip-cooldown", 251, 675, 165, 30);
        anchor.Add("vip-right-wait", "post-demo-vip-cooldown", 586, 675, 168, 30);
        anchor.Add("vip-close", "post-demo-vip-cooldown", 700, 526, 68, 75);
        anchor.Add("vip-coupon", "post-demo-vip-cooldown", 146, 686, 70, 67);
        anchor.Add("vip-shovel", "post-demo-vip-cooldown", 483, 681, 72, 66);
        anchor.Add("shop-home", "post-demo-vip-card", 381, 1265, 63, 59);
        anchor.Add("library-menu", "post-demo-home-collections", 99, 505, 132, 50);
        anchor.Add("farm-menu", "post-demo-home-collections", 109, 759, 260, 55);
        anchor.Add("library-home", "post-demo-home-collections", 451, 1264, 60, 67);
        anchor.Add("library-tab", "post-demo-farm-after-home", 242, 1269, 65, 60);
        anchor.Add("bookcase", "post-demo-bookshelf", 305, 172, 274, 49);
        anchor.Add("bookcase-more", "post-demo-bookshelf", 333, 1256, 230, 54);
        anchor.Add("bookcase-back", "post-demo-bookshelf", 84, 1233, 67, 93);
        anchor.Add("shrine-title", "post-demo-shrine", 306, 145, 282, 57);
        anchor.Add("shrine-return", "post-demo-shrine", 706, 165, 53, 64);
        anchor.Add("shrine-wait", "post-demo-shrine", 208, 870, 47, 52);
        anchor.Add("draw-result", "demo-1795949537823", 365, 266, 164, 48);
        anchor.Add("draw-continue", "demo-1795949537823", 348, 1257, 194, 55);
        anchor.Add("battle-tactics", "demo-1795949522739", 139, 775, 39, 50);
        anchor.Add("battle-pets", "demo-1795949522739", 268, 791, 47, 34);
        anchor.Add("battle-home", "demo-1795949522739", 109, 1271, 49, 51);
        anchor.Add("tactics-title", "demo-1795949540434", 274, 186, 341, 43);
        anchor.Add("tactics-close", "demo-1795949540434", 705, 218, 47, 53);
        anchor.Add("tactics-clock", "demo-1795949540434", 213, 859, 46, 47);
        anchor.Add("offline-title", "demo-1795949506439", 279, 310, 289, 43);
        anchor.Add("offline-claim", "demo-1795949506439", 515, 1004, 129, 44);
        anchor.Add("reward-title", "demo-1795949510388", 347, 168, 197, 53);
        anchor.Add("reward-ok", "demo-1795949518792", 366, 1238, 156, 47);
        anchor.Add("draw-ticket-icon", "demo-1795949550531", 223, 900, 47, 34);
    }

    internal static bool Home(Frame frame)
    {
        return frame.Has("home-trade") && frame.Has("home-battle");
    }

    internal static bool Battle(Frame frame)
    {
        return frame.Has("battle-tactics") && frame.Has("battle-pets") && frame.Has("battle-home");
    }

    internal void NormalizeRunningGame()
    {
        using (Frame screen = ui.WaitFor("Главная или боевой экран", f => Home(f) || Battle(f) || f.Has("offline-title")))
        {
            if (Home(screen))
                return;
            if (screen.Has("offline-title"))
            {
                if (!screen.Has("offline-claim"))
                    throw new InvalidOperationException("Не распознана кнопка получения наград за отсутствие.");
                ui.Tap(screen, "Забрать награды за отсутствие", 579, 1026);
            }
        }
        ReturnHomeFromBattle();
    }

    internal void ReturnHomeFromBattle()
    {
        for (int attempt = 0; attempt < 4; attempt++)
        {
            using (Frame screen = ui.WaitFor("Главная, боевой экран или награды", f => Home(f) || Battle(f) || RewardPanel(f), 30))
            {
                if (Home(screen))
                    return;
                if (Battle(screen))
                    ui.Tap(screen, "Вернуться на главную", 137, 1288);
                else
                    ui.Tap(screen, "Закрыть полученные награды", 446, 1257);
            }
            Thread.Sleep(550);
        }
        throw new InvalidOperationException("Не удалось вернуться на главную.");
    }

    private static bool RewardPanel(Frame frame)
    {
        return frame.Has("reward-title") && frame.Has("reward-ok");
    }

    internal void OpenVip()
    {
        using (Frame home = ui.WaitFor("Главная", f => Home(f) && f.Has("home-store")))
            ui.Tap(home, "Открыть магазин", 750, 1291);
        using (Frame shop = ui.WaitFor("Магазин", f => f.Has("shop-special") || (f.Has("shop-selected") && f.Has("shop-gift"))))
        {
            if (!shop.Has("shop-special"))
                ui.Tap(shop, "Открыть особые предложения", 135, 1164);
        }
        for (int attempt = 0; attempt < 5; attempt++)
        {
            using (Frame special = ui.WaitFor("Особые предложения", f => f.Has("shop-special")))
            {
                if (special.Has("vip-card") && special.Has("vip-open"))
                {
                    ui.Tap(special, "Открыть награды VIP", 684, 986);
                    return;
                }
                ui.Drag(special, "Прокрутить особые предложения к VIP", 404, 989, 257);
            }
            Thread.Sleep(850);
        }
        throw new InvalidOperationException("Карточка VIP не найдена в особых предложениях.");
    }

    internal void RunVip()
    {
        OpenVip();
        for (int attempt = 0; attempt < 3; attempt++)
        {
            using (Frame vip = ui.WaitFor("Награды VIP", f => f.Has("vip-title") && f.Has("vip-close")))
            {
                bool leftWaiting = vip.Has("vip-left-wait");
                bool rightWaiting = vip.Has("vip-right-wait");
                if (leftWaiting && rightWaiting)
                {
                    ui.Tap(vip, "Закрыть окно VIP", 734, 562);
                    break;
                }

                bool claimLeft = !leftWaiting && vip.Has("vip-coupon") && GreenClaim(vip, 273, 690, 418, 748);
                bool claimRight = !rightWaiting && vip.Has("vip-shovel") && GreenClaim(vip, 599, 690, 750, 748);
                if (!claimLeft && !claimRight)
                {
                    report("Доступные кнопки VIP пока не распознаны.");
                    ui.Tap(vip, "Закрыть окно VIP", 734, 562);
                    break;
                }
                if (attempt == 2)
                    throw new InvalidOperationException("Состояние наград VIP не обновилось после двух получений.");
                ui.Tap(vip, claimLeft ? "Забрать купоны VIP" : "Забрать лопаты VIP", claimLeft ? 343 : 674, 718);
                using (Frame changed = ui.WaitFor("Полученная награда VIP", f =>
                    RewardPanel(f) || (f.Has("vip-title") && f.Has(claimLeft ? "vip-left-wait" : "vip-right-wait"))))
                {
                    if (RewardPanel(changed))
                        ui.Tap(changed, "Закрыть начисленную награду", 446, 1257);
                }
            }
        }
        using (Frame shop = ui.WaitFor("Магазин после VIP", f => f.Has("shop-selected") && f.Has("shop-home")))
            ui.Tap(shop, "Вернуться из магазина на главную", 411, 1292);
        using (ui.WaitFor("Главная", Home)) { }
    }

    private static bool GreenClaim(Frame frame, int left, int top, int right, int bottom)
    {
        Point from = frame.Scale(left, top);
        Point to = frame.Scale(right, bottom);
        int green = 0;
        int samples = 0;
        for (int y = from.Y; y < to.Y; y += 3)
        for (int x = from.X; x < to.X; x += 3)
        {
            Color color = frame.Image.GetPixel(x, y);
            if (color.G >= 140 && color.G > color.R + 35 && color.G > color.B + 30)
                green++;
            samples++;
        }
        return samples > 0 && green > samples * 0.48;
    }

    internal void RunBooks()
    {
        using (Frame home = ui.WaitFor("Главная", f => Home(f) && f.Has("library-tab")))
            ui.Tap(home, "Открыть вкладку с книгами", 271, 1293);
        using (Frame menu = ui.WaitFor("Книги и фермерство", f => f.Has("library-menu") && f.Has("farm-menu")))
            ui.Tap(menu, "Открыть книжный шкаф", 366, 598);
        using (Frame shelf = ui.WaitFor("Книжный шкаф", f => f.Has("bookcase") && f.Has("bookcase-more")))
            ui.Tap(shelf, "Открыть Святилище", 446, 1282);

        RunCouponDrawer("Святилище", "shrine-title", "shrine-return", "shrine-wait",
            new Point(733, 194), new Point(286, 898), new Rectangle(278, 894, 65, 36), 878, 919, 3);
        using (Frame shelf = ui.WaitFor("Книжный шкаф", f => f.Has("bookcase") && f.Has("bookcase-back")))
            ui.Tap(shelf, "Вернуться из книжного шкафа", 113, 1274);
        using (Frame menu = ui.WaitFor("Книги и фермерство", f => f.Has("library-menu") && f.Has("library-home")))
            ui.Tap(menu, "Вернуться на главную", 479, 1290);
        using (ui.WaitFor("Главная", Home)) { }
    }

    internal void EnterBattle()
    {
        using (Frame home = ui.WaitFor("Главная", Home))
            ui.Tap(home, "Открыть боевой экран", 604, 1044);
        for (int attempt = 0; attempt < 3; attempt++)
        {
            using (Frame screen = ui.WaitFor("Боевой экран и награды за отсутствие",
                f => Battle(f) || (f.Has("offline-title") && f.Has("offline-claim")) || RewardPanel(f), 20))
            {
                if (Battle(screen))
                    return;
                if (RewardPanel(screen))
                    ui.Tap(screen, "Закрыть начисленную награду", 446, 1257);
                else
                    ui.Tap(screen, "Забрать награды за отсутствие", 579, 1026);
            }
        }
        using (ui.WaitFor("Боевой экран", Battle)) { }
    }

    internal void RunTactics()
    {
        using (Frame battle = ui.WaitFor("Боевой экран", Battle))
            ui.Tap(battle, "Открыть тактики", 157, 800);
        using (Frame items = ui.WaitFor("Инвентарь тактик", f => f.Has("bookcase-more") && f.Has("bookcase-back")))
            ui.Tap(items, "Открыть тактический сундук", 446, 1284);

        RunCouponDrawer("Тактический сундук", "tactics-title", "tactics-close", "tactics-clock",
            new Point(730, 245), new Point(284, 886), new Rectangle(278, 883, 65, 36), 864, 906, 4);

        using (Frame items = ui.WaitFor("Инвентарь тактик", f => f.Has("bookcase-more") && f.Has("bookcase-back")))
            ui.Tap(items, "Вернуться из тактик в бой", 115, 1275);
        using (ui.WaitFor("Боевой экран", Battle)) { }
    }

    private void RunCouponDrawer(string name, string titleAnchor, string closeAnchor, string clockAnchor,
        Point close, Point draw, Rectangle digitBox, int ticketTop, int ticketBottom, int limit)
    {
        bool[] oldCount = null;
        for (int attempt = 0; attempt <= limit; attempt++)
        {
            using (Frame drawer = ui.WaitFor(name + " с обновлённым счётчиком", frame =>
            {
                if (!frame.Has(titleAnchor) || !frame.Has(closeAnchor))
                    return false;
                if (frame.Has(clockAnchor))
                    return true;
                if (!frame.FindAlongY("draw-ticket-icon", ticketTop, ticketBottom, 0.85).Found)
                    return false;
                bool[] count = IdleOutpostDailyPets.ReadTicketCount(frame, digitBox);
                return count != null && (oldCount == null || IdleOutpostDailyPets.TicketCountChanged(oldCount, count));
            }))
            {
                if (drawer.Has(clockAnchor))
                {
                    report(name + " на перезарядке.");
                    ui.Tap(drawer, "Закрыть окно розыгрыша", close.X, close.Y);
                    return;
                }
                if (attempt == limit)
                    throw new InvalidOperationException("Достигнут предел дневных розыгрышей.");
                oldCount = IdleOutpostDailyPets.ReadTicketCount(drawer, digitBox);
                ui.Tap(drawer, "Начать дневной розыгрыш", draw.X, draw.Y);
            }

            using (Frame result = ui.WaitFor("Результат розыгрыша", f =>
                f.Has("draw-result") && f.Has("draw-continue"), 20))
            {
                ui.Tap(result, "Закрыть результат розыгрыша", 446, 1290);
            }
        }
    }
}
