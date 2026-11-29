using System;
using System.Diagnostics;
using System.Drawing;
using System.Threading;

internal static class IdleOutpostFarmRoutine
{
    private const int PollDelayMilliseconds = 220;
    private static readonly TimeSpan TransitionTimeout = TimeSpan.FromSeconds(6);
    private static readonly Size ReferenceSize = new Size(824, 1389);
    private static readonly Rectangle FarmTime = Rectangle.FromLTRB(389, 1081, 507, 1107);
    private static readonly Rectangle TicketCount = Rectangle.FromLTRB(444, 59, 491, 89);

    internal static IdleOutpostFarm.FarmState SkipQuarterHour(IdleOutpostWindow window, IdleOutpostFarm farm, out bool advanced)
    {
        Observation current = WaitForStableObservation(window, farm, null);
        advanced = false;
        if (current.State != IdleOutpostFarm.FarmState.DayAvailable)
            return current.State;

        window.Click(current.Bounds, current.ButtonPoint.Value);
        Observation after = WaitForStableObservation(window, farm, current);
        advanced = after.Progress.TicketsChanged(current.Progress);
        return after.State;
    }

    private static Observation WaitForStableObservation(IdleOutpostWindow window, IdleOutpostFarm farm, Observation beforeClick)
    {
        Stopwatch elapsed = Stopwatch.StartNew();
        Observation previous = null;
        Observation last = null;
        while (elapsed.Elapsed < TransitionTimeout)
        {
            last = Capture(window, farm);
            if (beforeClick != null && last.Bounds != beforeClick.Bounds)
                throw new InvalidOperationException("Границы окна изменились после нажатия «Пропуск +15м».");

            if (last.State != IdleOutpostFarm.FarmState.Unknown && previous != null &&
                last.IsStableWith(previous) && (beforeClick == null ||
                last.State != IdleOutpostFarm.FarmState.DayAvailable || last.Progress.TicketsChanged(beforeClick.Progress)))
            {
                return last;
            }

            previous = last;
            IdleOutpostWindow.CheckEscape();
            Thread.Sleep(PollDelayMilliseconds);
        }

        if (beforeClick != null && last != null && last.State == IdleOutpostFarm.FarmState.DayAvailable)
        {
            throw new InvalidOperationException(
                "После нажатия «Пропуск +15м» счётчик билетов не изменился. Проход остановлен.");
        }

        throw new InvalidOperationException(beforeClick == null
            ? "Сценарий не распознал кнопку «Пропуск +15м» на ферме."
            : "После нажатия «Пропуск +15м» экран фермы не стабилизировался.");
    }

    private static Observation Capture(IdleOutpostWindow window, IdleOutpostFarm farm)
    {
        Rectangle bounds;
        using (Bitmap screen = window.Capture(out bounds))
        {
            IdleOutpostFarm.Result result = farm.Classify(screen);
            ProgressSignature progress = result.State != IdleOutpostFarm.FarmState.Unknown
                ? new ProgressSignature(screen)
                : null;
            return new Observation(result.State, bounds, result.ButtonPoint, progress);
        }
    }

    private sealed class Observation
    {
        internal readonly IdleOutpostFarm.FarmState State;
        internal readonly Rectangle Bounds;
        internal readonly Point? ButtonPoint;
        internal readonly ProgressSignature Progress;

        internal Observation(IdleOutpostFarm.FarmState state, Rectangle bounds, Point? buttonPoint, ProgressSignature progress)
        {
            State = state;
            Bounds = bounds;
            ButtonPoint = buttonPoint;
            Progress = progress;
        }

        internal bool IsStableWith(Observation other)
        {
            if (State != other.State || Bounds != other.Bounds)
                return false;

            if (State != IdleOutpostFarm.FarmState.DayAvailable)
                return !Progress.TicketsChanged(other.Progress);

            Point first = ButtonPoint.Value;
            Point second = other.ButtonPoint.Value;
            return Math.Abs(first.X - second.X) <= 4 && Math.Abs(first.Y - second.Y) <= 4 &&
                !Progress.HasChanged(other.Progress);
        }
    }

    private sealed class ProgressSignature
    {
        private readonly bool[] time;
        private readonly bool[] tickets;

        internal ProgressSignature(Bitmap screen)
        {
            time = ReadWhiteText(screen, FarmTime);
            tickets = ReadWhiteText(screen, TicketCount);
        }

        internal bool HasChanged(ProgressSignature other)
        {
            return TextChanged(time, other.time) || TicketsChanged(other);
        }

        internal bool TicketsChanged(ProgressSignature other)
        {
            return TextChanged(tickets, other.tickets);
        }

        private static bool[] ReadWhiteText(Bitmap screen, Rectangle reference)
        {
            int left = Scale(reference.Left, ReferenceSize.Width, screen.Width);
            int right = Scale(reference.Right, ReferenceSize.Width, screen.Width);
            int top = Scale(reference.Top, ReferenceSize.Height, screen.Height);
            int bottom = Scale(reference.Bottom, ReferenceSize.Height, screen.Height);
            bool[] text = new bool[(right - left) * (bottom - top)];
            int index = 0;
            for (int y = top; y < bottom; y++)
            {
                for (int x = left; x < right; x++)
                {
                    Color color = screen.GetPixel(x, y);
                    int darkestChannel = Math.Min(color.R, Math.Min(color.G, color.B));
                    int lightestChannel = Math.Max(color.R, Math.Max(color.G, color.B));
                    text[index++] = darkestChannel >= 170 && lightestChannel - darkestChannel <= 45;
                }
            }

            return text;
        }

        private static bool TextChanged(bool[] before, bool[] after)
        {
            int minimumDifferences = Math.Max(4, (int)Math.Ceiling(before.Length * 0.012));
            int differences = 0;
            for (int i = 0; i < before.Length; i++)
            {
                if (before[i] != after[i] && ++differences >= minimumDifferences)
                    return true;
            }

            return false;
        }

        private static int Scale(int coordinate, int referenceSize, int screenSize)
        {
            return (int)Math.Round((double)coordinate * screenSize / referenceSize, MidpointRounding.AwayFromZero);
        }
    }
}
