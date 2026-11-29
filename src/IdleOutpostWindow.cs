using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

internal sealed class IdleOutpostWindow
{
    private const string GameTitle = "Idle Outpost";
    private const int EscapeKey = 0x1b;
    private const uint MouseDown = 0x0002;
    private const uint MouseUp = 0x0004;
    private const uint RootWindow = 2;
    private readonly IntPtr handle;

    private IdleOutpostWindow(IntPtr handle)
    {
        this.handle = handle;
    }

    internal static void EnablePerMonitorDpi()
    {
        SetProcessDpiAwarenessContext(new IntPtr(-4));
    }

    internal static IdleOutpostWindow AttachToRunningGame()
    {
        IntPtr game = FindGame();
        if (game == IntPtr.Zero)
            throw new InvalidOperationException("Открой Idle Outpost, дождись главного экрана и запусти сценарий ещё раз.");

        if (IsIconic(game))
            ShowWindowAsync(game, 9);
        if (GetForegroundWindow() != game)
            SetForegroundWindow(game);

        Stopwatch focusWait = Stopwatch.StartNew();
        while (GetForegroundWindow() != game && focusWait.Elapsed < TimeSpan.FromSeconds(4))
        {
            CheckEscape();
            Thread.Sleep(100);
        }

        IdleOutpostWindow window = new IdleOutpostWindow(game);
        window.RequireForeground();
        return window;
    }

    private static IntPtr FindGame()
    {
        IntPtr found = IntPtr.Zero;
        int count = 0;
        EnumWindows(delegate(IntPtr window, IntPtr unused)
        {
            if (!IsWindowVisible(window))
                return true;

            StringBuilder title = new StringBuilder(260);
            GetWindowText(window, title, title.Capacity);
            if (!title.ToString().StartsWith(GameTitle, StringComparison.OrdinalIgnoreCase))
                return true;

            uint processId;
            GetWindowThreadProcessId(window, out processId);
            try
            {
                using (Process process = Process.GetProcessById((int)processId))
                {
                    if (!String.Equals(process.ProcessName, "crosvm", StringComparison.OrdinalIgnoreCase))
                        return true;
                }
            }
            catch (ArgumentException)
            {
                return true;
            }

            count++;
            found = window;
            return true;
        }, IntPtr.Zero);

        if (count > 1)
            throw new InvalidOperationException("Открыто несколько окон Idle Outpost.");
        return found;
    }

    internal Bitmap Capture(out Rectangle bounds)
    {
        RequireForeground();
        bounds = GetBounds();
        Bitmap frame = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format24bppRgb);
        try
        {
            using (Graphics graphics = Graphics.FromImage(frame))
                graphics.CopyFromScreen(bounds.Location, Point.Empty, bounds.Size, CopyPixelOperation.SourceCopy);
            RequireForeground();
            return frame;
        }
        catch
        {
            frame.Dispose();
            throw;
        }
    }

    internal void Click(Rectangle observedBounds, Point clientPoint)
    {
        MoveCursor(observedBounds, clientPoint);
        mouse_event(MouseDown, 0, 0, 0, UIntPtr.Zero);
        mouse_event(MouseUp, 0, 0, 0, UIntPtr.Zero);
    }

    internal void Drag(Rectangle observedBounds, Point from, Point to)
    {
        MoveCursor(observedBounds, from);
        mouse_event(MouseDown, 0, 0, 0, UIntPtr.Zero);
        try
        {
            const int positions = 14;
            for (int index = 1; index <= positions; index++)
            {
                Thread.Sleep(16);
                Point next = new Point(from.X + (to.X - from.X) * index / positions,
                    from.Y + (to.Y - from.Y) * index / positions);
                MoveCursor(observedBounds, next);
            }
        }
        finally
        {
            mouse_event(MouseUp, 0, 0, 0, UIntPtr.Zero);
        }
    }

    private void MoveCursor(Rectangle observedBounds, Point clientPoint)
    {
        RequireForeground();
        Rectangle currentBounds = GetBounds();
        Point screenPoint = new Point(currentBounds.X + clientPoint.X, currentBounds.Y + clientPoint.Y);
        if (currentBounds != observedBounds || !currentBounds.Contains(screenPoint) ||
            GetAncestor(WindowFromPoint(screenPoint), RootWindow) != handle)
            throw new InvalidOperationException("Окно игры изменилось или перекрыто. Действие отменено.");

        if (!SetCursorPos(screenPoint.X, screenPoint.Y) || Cursor.Position != screenPoint)
            throw new InvalidOperationException("Не удалось переместить курсор в окне игры.");

        RequireForeground();
        if (GetAncestor(WindowFromPoint(screenPoint), RootWindow) != handle)
            throw new InvalidOperationException("Выбранная область игры перекрыта. Действие отменено.");
    }

    internal static void CheckEscape()
    {
        if ((GetAsyncKeyState(EscapeKey) & 0x8001) != 0)
            throw new OperationCanceledException("Проход остановлен клавишей Esc.");
    }

    private void RequireForeground()
    {
        CheckEscape();
        if (GetForegroundWindow() != handle)
            throw new InvalidOperationException("Окно Idle Outpost потеряло фокус. Проход остановлен.");
    }

    private Rectangle GetBounds()
    {
        NativeRect bounds;
        if (DwmGetWindowAttribute(handle, 9, out bounds, Marshal.SizeOf(typeof(NativeRect))) != 0 &&
            !GetWindowRect(handle, out bounds))
            throw new InvalidOperationException("Не удалось определить границы окна игры.");

        Rectangle result = Rectangle.FromLTRB(bounds.Left, bounds.Top, bounds.Right, bounds.Bottom);
        if (result.Width < 100 || result.Height < 100 || !Screen.FromRectangle(result).Bounds.Contains(result))
            throw new InvalidOperationException("Для прохода окно игры должно целиком помещаться на одном мониторе.");
        return result;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        internal int Left;
        internal int Top;
        internal int Right;
        internal int Bottom;
    }

    private delegate bool EnumWindowsCallback(IntPtr window, IntPtr unused);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsCallback callback, IntPtr unused);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr window);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr window);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr window);

    [DllImport("user32.dll")]
    private static extern bool ShowWindowAsync(IntPtr window, int command);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr window, StringBuilder title, int capacity);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr window, out NativeRect bounds);

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out NativeRect bounds, int size);

    [DllImport("user32.dll")]
    private static extern IntPtr WindowFromPoint(Point point);

    [DllImport("user32.dll")]
    private static extern IntPtr GetAncestor(IntPtr window, uint flag);

    [DllImport("user32.dll")]
    private static extern bool SetCursorPos(int x, int y);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int virtualKey);

    [DllImport("user32.dll")]
    private static extern bool SetProcessDpiAwarenessContext(IntPtr context);

    [DllImport("user32.dll")]
    private static extern void mouse_event(uint flags, uint dx, uint dy, uint data, UIntPtr extraInfo);
}
