using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Frame = IdleOutpostInteraction.Frame;

internal static class IdleOutpostFarmApp
{
    private const string Title = "Idle Outpost — ферма до ночи";
    private const string DayReference = "farm-day-1150pm";
    private const string NightReference = "demo-1795949468699";

    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "--self-test")
            return VerifyReferences();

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
                Show("Проход фермы уже запущен.", MessageBoxIcon.Information);
                return 1;
            }

            try
            {
                IdleOutpostWindow.EnablePerMonitorDpi();
                IdleOutpostAnchors anchors = CreateAnchors();
                IdleOutpostFarm farm = CreateFarm();
                IdleOutpostWindow window = IdleOutpostWindow.AttachToRunningGame();
                IdleOutpostInteraction ui = new IdleOutpostInteraction(window, anchors, delegate(string message) { });
                OpenFarm(ui, farm);
                IdleOutpostFarmCycle cycle = new IdleOutpostFarmCycle(window, ui, farm);
                Show(cycle.Run(), MessageBoxIcon.Information);
                return 0;
            }
            catch (OperationCanceledException error)
            {
                Show(error.Message, MessageBoxIcon.Information);
                return 2;
            }
            catch (Exception error)
            {
                Show(error.Message, MessageBoxIcon.Warning);
                return 1;
            }
            finally
            {
                active.ReleaseMutex();
            }
        }
    }

    internal static void OpenFarm(IdleOutpostInteraction ui, IdleOutpostFarm farm)
    {
        using (Frame start = ui.WaitFor("Главная, вкладка с фермерством или ферма", f =>
            Home(f) || Collections(f) || OnFarm(f, farm), 12))
        {
            if (OnFarm(start, farm))
                return;
            if (Home(start))
                ui.Tap(start, "Открыть вкладку с книгами и фермерством", 275, 1294);
        }

        using (Frame collections = ui.WaitFor("Вкладка с книгами и фермерством", Collections))
            ui.Tap(collections, "Открыть фермерство", 426, 844);
        using (ui.WaitFor("Ферма", f => OnFarm(f, farm))) { }
    }

    internal static bool OnFarm(Frame frame, IdleOutpostFarm farm)
    {
        return frame.Has("farm-header", 0.86) &&
            farm.Classify(frame.Image).State != IdleOutpostFarm.FarmState.Unknown;
    }

    internal static bool Home(Frame frame)
    {
        return frame.Has("home-trade") && frame.Has("home-battle") && frame.Has("home-collections");
    }

    internal static bool Collections(Frame frame)
    {
        return frame.Has("books-tile") && frame.Has("farm-tile");
    }

    internal static IdleOutpostAnchors CreateAnchors()
    {
        IdleOutpostAnchors anchors = new IdleOutpostAnchors();
        anchors.Add("home-trade", "post-demo-farm-after-home", 245, 1004, 86, 43);
        anchors.Add("home-battle", "post-demo-farm-after-home", 553, 1004, 108, 43);
        anchors.Add("home-collections", "post-demo-farm-after-home", 243, 1270, 67, 52);
        anchors.Add("books-tile", "post-demo-home-collections", 97, 507, 134, 48);
        anchors.Add("farm-tile", "post-demo-home-collections", 111, 765, 252, 47);
        anchors.Add("farm-header", DayReference, 318, 139, 178, 32);
        anchors.Add("farm-collect", "demo-1795949465444", 378, 241, 134, 40);
        anchors.Add("farm-reward-title", "post-demo-trade-reward", 351, 167, 190, 55);
        anchors.Add("farm-reward-ok", "post-demo-trade-reward", 368, 1235, 159, 54);
        anchors.Add("farm-return", "post-demo-farm-night", 105, 1250, 64, 69);
        return anchors;
    }

    internal static Bitmap GetReference(string name)
    {
        Assembly assembly = typeof(IdleOutpostFarmApp).Assembly;
        using (Stream stream = assembly.GetManifestResourceStream(name + ".jpg"))
        {
            if (stream == null)
                throw new InvalidOperationException("Потерян образец экрана «" + name + "».");
            using (Bitmap image = new Bitmap(stream))
                return new Bitmap(image);
        }
    }

    internal static IdleOutpostFarm CreateFarm()
    {
        using (Bitmap day = GetReference(DayReference))
        using (Bitmap night = GetReference(NightReference))
            return new IdleOutpostFarm(day, night);
    }

    private static int VerifyReferences()
    {
        IdleOutpostAnchors anchors = CreateAnchors();
        IdleOutpostFarm farm = CreateFarm();
        using (Frame home = new Frame(GetReference("post-demo-farm-after-home"), Rectangle.Empty, anchors))
        using (Frame collections = new Frame(GetReference("post-demo-home-collections"), Rectangle.Empty, anchors))
        using (Frame day = new Frame(GetReference(DayReference), Rectangle.Empty, anchors))
        using (Frame night = new Frame(GetReference(NightReference), Rectangle.Empty, anchors))
        using (Frame harvest = new Frame(GetReference("demo-1795949465444"), Rectangle.Empty, anchors))
        using (Frame reward = new Frame(GetReference("post-demo-trade-reward"), Rectangle.Empty, anchors))
        {
            bool passed = Home(home) && Collections(collections) && OnFarm(day, farm) && OnFarm(night, farm)
                && !Collections(home) && !Home(collections) && !OnFarm(home, farm)
                && farm.Classify(day.Image).State == IdleOutpostFarm.FarmState.DayAvailable
                && farm.Classify(night.Image).State == IdleOutpostFarm.FarmState.Night
                && !farm.Classify(night.Image).ButtonPoint.HasValue
                && harvest.Has("farm-collect") && !day.Has("farm-collect")
                && reward.Has("farm-reward-title") && reward.Has("farm-reward-ok");
            return passed ? 0 : 1;
        }
    }

    private static void Show(string message, MessageBoxIcon icon)
    {
        MessageBox.Show(message, Title, MessageBoxButtons.OK, icon, MessageBoxDefaultButton.Button1,
            MessageBoxOptions.DefaultDesktopOnly);
    }
}
