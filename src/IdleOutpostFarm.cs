using System;
using System.Drawing;

public sealed class IdleOutpostFarm
{
    private static readonly Size ReferenceFrameSize = new Size(824, 1389);
    private static readonly Rectangle ReferenceViewport = new Rectangle(65, 36, 758, 1352);

    public enum FarmState
    {
        Unknown,
        DayAvailable,
        Night,
        Unavailable
    }

    public sealed class Result
    {
        internal Result(FarmState state, Point? buttonPoint = null)
        {
            State = state;
            ButtonPoint = buttonPoint;
        }

        public FarmState State { get; private set; }
        public Point? ButtonPoint { get; private set; }
    }

    private readonly IdleOutpostVisual.Template farmHeader;
    private readonly IdleOutpostVisual.Template dayLandscape;
    private readonly IdleOutpostVisual.Template nightLandscape;
    private readonly IdleOutpostVisual.Template dayCaption;
    private readonly IdleOutpostVisual.Template nightCaption;
    private readonly IdleOutpostVisual.Template dayTicket;
    private readonly IdleOutpostVisual.Template dayButtonFill;
    private readonly IdleOutpostVisual.Template nightButtonFill;

    public IdleOutpostFarm(Bitmap dayReference, Bitmap nightReference)
    {
        ValidateReference(dayReference, "dayReference");
        ValidateReference(nightReference, "nightReference");

        Rectangle header = new Rectangle(320, 141, 175, 29);
        Rectangle landscape = new Rectangle(589, 302, 149, 97);
        Rectangle caption = new Rectangle(486, 1249, 186, 33);
        Rectangle ticket = new Rectangle(535, 1281, 56, 42);
        Rectangle fill = new Rectangle(624, 1287, 45, 33);

        using (Bitmap day = dayReference.Clone(ReferenceViewport, dayReference.PixelFormat))
        using (Bitmap night = nightReference.Clone(ReferenceViewport, nightReference.PixelFormat))
        {
            farmHeader = CreateTemplate(day, header);
            dayLandscape = CreateTemplate(day, landscape);
            nightLandscape = CreateTemplate(night, landscape);
            dayCaption = CreateTemplate(day, caption);
            nightCaption = CreateTemplate(night, caption);
            dayTicket = CreateTemplate(day, ticket);
            dayButtonFill = CreateTemplate(day, fill);
            nightButtonFill = CreateTemplate(night, fill);
        }
    }

    public Result Classify(Bitmap screen)
    {
        if (screen == null)
        {
            throw new ArgumentNullException("screen");
        }

        Rectangle viewport = Rectangle.FromLTRB(
            Scale(ReferenceViewport.Left, ReferenceFrameSize.Width, screen.Width),
            Scale(ReferenceViewport.Top, ReferenceFrameSize.Height, screen.Height),
            Scale(ReferenceViewport.Right, ReferenceFrameSize.Width, screen.Width),
            Scale(ReferenceViewport.Bottom, ReferenceFrameSize.Height, screen.Height));
        return Classify(screen, viewport);
    }

    public Result Classify(Bitmap screen, Rectangle gameViewport)
    {
        if (screen == null)
        {
            throw new ArgumentNullException("screen");
        }

        if (gameViewport.Width <= 0 || gameViewport.Height <= 0 ||
            gameViewport.X < 0 || gameViewport.Y < 0 ||
            gameViewport.X > screen.Width - gameViewport.Width || gameViewport.Y > screen.Height - gameViewport.Height)
        {
            throw new ArgumentOutOfRangeException("gameViewport");
        }

        if (!Find(screen, gameViewport, farmHeader, 10, 0.80).Found)
        {
            return new Result(FarmState.Unknown);
        }

        if (Find(screen, gameViewport, nightButtonFill, 4, 0.92).Found &&
            Find(screen, gameViewport, nightCaption, 4, 0.80).Found)
        {
            return new Result(Find(screen, gameViewport, nightLandscape, 6, 0.86).Found
                ? FarmState.Night
                : FarmState.Unavailable);
        }

        if (!Find(screen, gameViewport, dayButtonFill, 4, 0.92).Found)
        {
            return new Result(FarmState.Unknown);
        }

        IdleOutpostVisual.Match orangeCaption = Find(screen, gameViewport, dayCaption, 4, 0.76);
        if (!orangeCaption.Found ||
            !Find(screen, gameViewport, dayTicket, 4, 0.82).Found ||
            !Find(screen, gameViewport, dayLandscape, 6, 0.86).Found)
        {
            return new Result(FarmState.Unknown);
        }

        return new Result(FarmState.DayAvailable, new Point(
            orangeCaption.Bounds.X + orangeCaption.Bounds.Width / 2,
            orangeCaption.Bounds.Y + orangeCaption.Bounds.Height / 2));
    }

    private static IdleOutpostVisual.Template CreateTemplate(Bitmap reference, Rectangle windowCrop)
    {
        windowCrop.Offset(-ReferenceViewport.X, -ReferenceViewport.Y);
        return IdleOutpostVisual.CreateTemplate(reference, windowCrop);
    }

    private static IdleOutpostVisual.Match Find(
        Bitmap screen, Rectangle viewport, IdleOutpostVisual.Template template, int offset, double minimumSimilarity)
    {
        Rectangle expectedBounds = template.GetExpectedBounds(viewport);
        IdleOutpostVisual.Match match = IdleOutpostVisual.Find(screen, template, expectedBounds, 0, 30, minimumSimilarity);
        if (match.Found)
        {
            return match;
        }

        int scaledOffset = Math.Max(2, Scale(offset, ReferenceViewport.Height, viewport.Height));
        return IdleOutpostVisual.Find(screen, template, expectedBounds, scaledOffset, 30, minimumSimilarity);
    }

    private static int Scale(int value, int referenceSize, int screenSize)
    {
        return (int)Math.Round((double)value * screenSize / referenceSize, MidpointRounding.AwayFromZero);
    }

    private static void ValidateReference(Bitmap reference, string parameterName)
    {
        if (reference == null)
        {
            throw new ArgumentNullException(parameterName);
        }

        if (reference.Size != ReferenceFrameSize)
        {
            throw new ArgumentException("The reference must be a full 824 × 1389 game window.", parameterName);
        }
    }
}
