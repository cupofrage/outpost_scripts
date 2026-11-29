using System;
using System.Diagnostics;
using System.Drawing;
using System.Threading;

internal sealed class IdleOutpostPetCards
{
    internal const string CardReference = "demo-1795949553158";
    internal const string WideCountReference = "demo-1795949555780";
    internal const string ResultReference = "demo-1795949583433";
    private const int MaxConfirmations = 12;
    private static readonly Rectangle CountCaption = new Rectangle(297, 1020, 267, 37);
    private readonly IdleOutpostAnchors anchors;

    internal enum CardState { Unknown, Confirm, NoGreenCheck, Result }

    internal sealed class Observation
    {
        internal readonly CardState State;
        internal readonly Point Check;
        internal readonly CardCount Count;

        internal Observation(CardState state, Point check = default(Point), CardCount count = null)
        {
            State = state;
            Check = check;
            Count = count;
        }
    }

    internal IdleOutpostPetCards(string referenceFolder = null)
    {
        anchors = new IdleOutpostAnchors(referenceFolder);
        anchors.Add("cards-title", CardReference, 288, 111, 317, 38);
        anchors.Add("cards-count", CardReference, CountCaption.X, CountCaption.Y, CountCaption.Width, CountCaption.Height);
        anchors.Add("cards-count-wide", WideCountReference, 291, 1020, 279, 37);
        anchors.Add("cards-green", CardReference, 641, 1080, 91, 75);
        anchors.Add("cards-result", ResultReference, 245, 124, 402, 49);
        anchors.Add("cards-score", ResultReference, 369, 347, 110, 42);
    }

    internal Observation Inspect(Bitmap frame)
    {
        if (Math.Abs((double)frame.Width / frame.Height - 824.0 / 1389.0) > 0.035)
            return new Observation(CardState.Unknown);

        if (Locate("cards-result", frame, 0.85).Found && Locate("cards-score", frame, 0.86).Found)
            return new Observation(CardState.Result);

        if (!Locate("cards-title", frame, 0.84).Found)
            return new Observation(CardState.Unknown);
        IdleOutpostVisual.Match caption = Locate("cards-count", frame, 0.80);
        if (!caption.Found)
            caption = Locate("cards-count-wide", frame, 0.80);
        if (!caption.Found)
            return new Observation(CardState.Unknown);

        IdleOutpostVisual.Match button = Locate("cards-green", frame, 0.83);
        CardCount count = CardCount.Read(frame, caption.Bounds);
        if (count == null)
            return new Observation(CardState.Unknown);
        if (!button.Found)
            return new Observation(CardState.NoGreenCheck, count: count);
        return new Observation(CardState.Confirm,
            new Point(button.Bounds.Left + button.Bounds.Width / 2, button.Bounds.Top + button.Bounds.Height / 2), count);
    }

    private IdleOutpostVisual.Match Locate(string key, Bitmap frame, double threshold)
    {
        IdleOutpostVisual.Match exact = anchors.Match(key, frame, 0, threshold);
        return exact.Found ? exact : anchors.Match(key, frame, 11, threshold);
    }

    internal int Run(IdleOutpostWindow window)
    {
        if (window == null)
            throw new ArgumentNullException("window");
        return Run(window.Capture, window.Click, TimeSpan.FromSeconds(6));
    }

    internal delegate Bitmap CaptureFrame(out Rectangle bounds);

    internal int Run(CaptureFrame capture, Action<Rectangle, Point> click, TimeSpan wait)
    {
        Rectangle bounds;
        Observation current = WaitForCards(capture, null, wait, out bounds);
        int clicks = 0;
        while (current.State == CardState.Confirm)
        {
            if (clicks == MaxConfirmations)
                throw new InvalidOperationException("Достигнут предел подтверждений за один розыгрыш.");

            click(bounds, current.Check);
            clicks++;
            current = WaitForCards(capture, current, wait, out bounds);
        }
        return clicks;
    }

    private Observation WaitForCards(CaptureFrame capture, Observation before, TimeSpan timeout, out Rectangle bounds)
    {
        Stopwatch elapsed = Stopwatch.StartNew();
        Rectangle previousBounds = Rectangle.Empty;
        Observation previous = null;
        long missingGreenSince = -1;

        do
        {
            Observation current;
            using (Bitmap image = capture(out bounds))
                current = Inspect(image);

            bool stable = previous != null && bounds == previousBounds && Stable(current, previous);
            if (stable && current.State == CardState.Result)
                return current;
            if (stable && current.State == CardState.Confirm && (before == null || current.Count.DiffersFrom(before.Count)))
                return current;
            if (stable && current.State == CardState.NoGreenCheck)
            {
                if (missingGreenSince < 0)
                    missingGreenSince = elapsed.ElapsedMilliseconds;
                if (elapsed.ElapsedMilliseconds - missingGreenSince >= 1500)
                    return current;
            }
            else
                missingGreenSince = -1;

            previous = current;
            previousBounds = bounds;
            Thread.Sleep(120);
        } while (elapsed.Elapsed < timeout);

        throw new InvalidOperationException(before == null
            ? "Открой экран выбора карточек питомцев и запусти сценарий ещё раз."
            : "После нажатия не удалось подтвердить переход к следующей карточке. Повторное нажатие отменено.");
    }

    private static bool Stable(Observation current, Observation previous)
    {
        return current.State == previous.State && current.State != CardState.Unknown &&
            (current.Count == null || !current.Count.DiffersFrom(previous.Count)) &&
            Math.Abs(current.Check.X - previous.Check.X) <= 4 && Math.Abs(current.Check.Y - previous.Check.Y) <= 4;
    }

    internal sealed class CardCount
    {
        private const int Width = 64;
        private const int Height = 38;
        private readonly bool[] ink;
        private readonly int inkCount;

        private CardCount(bool[] ink, int inkCount)
        {
            this.ink = ink;
            this.inkCount = inkCount;
        }

        internal static CardCount Read(Bitmap frame, Rectangle caption)
        {
            // Start just after the matched caption, so movement of the line does not look like a new number.
            int left = caption.Right + Scale(1, frame.Width, 824);
            int top = caption.Y;
            bool[] raw = new bool[Width * Height];
            int minX = Width;
            int minY = Height;
            int count = 0;
            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++)
                {
                    int sampleX = left + Scale(x, frame.Width, 824);
                    int sampleY = top + Scale(y, frame.Height, 1389);
                    if (sampleX >= frame.Width || sampleY >= frame.Height)
                        continue;
                    Color sample = frame.GetPixel(sampleX, sampleY);
                    if (sample.R < 170 || sample.G < 165 || sample.B < 155 || sample.R - sample.B > 40)
                        continue;
                    raw[y * Width + x] = true;
                    minX = Math.Min(minX, x);
                    minY = Math.Min(minY, y);
                    count++;
                }
            }
            if (count < 40 || count > 1050)
                return null;

            bool[] aligned = new bool[raw.Length];
            for (int y = minY; y < Height; y++)
                Array.Copy(raw, y * Width + minX, aligned, (y - minY) * Width, Width - minX);
            return new CardCount(aligned, count);
        }

        internal bool DiffersFrom(CardCount other)
        {
            int mismatch = 0;
            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++)
                {
                    int index = y * Width + x;
                    if (ink[index] && !Neighbor(other.ink, x, y) || other.ink[index] && !Neighbor(ink, x, y))
                        mismatch++;
                }
            }
            return mismatch >= Math.Max(12, (inkCount + other.inkCount) * 0.075);
        }

        private static bool Neighbor(bool[] glyph, int x, int y)
        {
            return glyph[y * Width + x] || (x > 0 && glyph[y * Width + x - 1]) ||
                (x + 1 < Width && glyph[y * Width + x + 1]) || (y > 0 && glyph[(y - 1) * Width + x]) ||
                (y + 1 < Height && glyph[(y + 1) * Width + x]);
        }

        private static int Scale(int position, int actual, int reference)
        {
            return (int)Math.Round((double)position * actual / reference);
        }
    }
}
