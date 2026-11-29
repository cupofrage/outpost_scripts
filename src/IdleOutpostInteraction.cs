using System;
using System.Diagnostics;
using System.Drawing;
using System.Threading;

internal sealed class IdleOutpostInteraction
{
    internal sealed class Frame : IDisposable
    {
        private readonly IdleOutpostAnchors anchors;
        internal readonly Bitmap Image;
        internal readonly Rectangle Bounds;

        internal Frame(Bitmap image, Rectangle bounds, IdleOutpostAnchors anchors)
        {
            Image = image;
            Bounds = bounds;
            this.anchors = anchors;
        }

        internal bool Has(string anchor, double threshold = 0.83)
        {
            return Match(anchor, threshold).Found;
        }

        internal IdleOutpostVisual.Match Match(string anchor, double threshold = 0.83)
        {
            IdleOutpostVisual.Match exact = anchors.Match(anchor, Image, 0, threshold);
            return exact.Found ? exact : anchors.Match(anchor, Image, 7, threshold);
        }

        internal IdleOutpostVisual.Match FindAlongY(string anchor, int minY, int maxY, double threshold = 0.90)
        {
            return anchors.FindAlongY(anchor, Image, minY, maxY, threshold);
        }

        internal Point Scale(int x, int y)
        {
            return new Point((int)Math.Round(x * Image.Width / 824.0), (int)Math.Round(y * Image.Height / 1389.0));
        }

        public void Dispose()
        {
            Image.Dispose();
        }
    }

    private readonly IdleOutpostWindow window;
    private readonly IdleOutpostAnchors anchors;
    private readonly Action<string> report;

    internal IdleOutpostInteraction(IdleOutpostWindow gameWindow, IdleOutpostAnchors anchors, Action<string> report)
    {
        window = gameWindow;
        this.anchors = anchors;
        this.report = report;
    }

    internal Frame Capture()
    {
        Rectangle bounds;
        Bitmap image = window.Capture(out bounds);
        if (Math.Abs((double)image.Width / image.Height - 824.0 / 1389) > 0.035)
        {
            image.Dispose();
            throw new InvalidOperationException("Выставь вертикальное окно Idle Outpost как во время показа.");
        }
        return new Frame(image, bounds, anchors);
    }

    internal Frame WaitFor(string screen, Func<Frame, bool> ready, int timeoutSeconds = 12)
    {
        Stopwatch elapsed = Stopwatch.StartNew();
        bool wasReady = false;
        while (elapsed.Elapsed < TimeSpan.FromSeconds(timeoutSeconds))
        {
            Frame frame = Capture();
            bool keep = false;
            try
            {
                bool isReady = ready(frame);
                if (isReady && wasReady)
                {
                    keep = true;
                    return frame;
                }
                wasReady = isReady;
            }
            finally
            {
                if (!keep)
                    frame.Dispose();
            }
            Thread.Sleep(220);
        }
        throw new InvalidOperationException("Не удалось дождаться экрана «" + screen + "».");
    }

    internal void Tap(Frame frame, string action, int x, int y)
    {
        Tap(frame, action, frame.Scale(x, y));
    }

    internal void Tap(Frame frame, string action, Point point)
    {
        report(action);
        window.Click(frame.Bounds, point);
    }

    internal void Drag(Frame frame, string action, int x, int fromY, int toY)
    {
        report(action);
        window.Drag(frame.Bounds, frame.Scale(x, fromY), frame.Scale(x, toY));
    }
}
