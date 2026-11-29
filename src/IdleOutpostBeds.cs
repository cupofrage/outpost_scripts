using System;
using System.Drawing;

internal static class IdleOutpostBeds
{
    private const int ReferenceWidth = 824;
    private const int ReferenceHeight = 1389;
    private const int SignatureColumns = 8;
    private const int SignatureRows = 7;
    private const ulong SignatureMask = (1UL << (SignatureColumns * SignatureRows)) - 1;

    internal enum State
    {
        Unknown,
        Empty,
        Seeded,
        Growing,
        Ripe,
        Locked
    }

    internal sealed class Bed
    {
        internal Bed(int id, Point point, State status, ulong cropCountSignature)
        {
            Id = id;
            Point = point;
            Status = status;
            CropCountSignature = cropCountSignature;
        }

        internal int Id { get; private set; }
        internal Point Point { get; private set; }
        internal State Status { get; private set; }
        internal ulong CropCountSignature { get; private set; }
    }

    // The farm groups its ground into nine positions. Each unlocked position is one
    // actionable bed of four tiles with a single sign and a single growth timer.
    internal static Bed[] Inspect(Bitmap frame)
    {
        if (frame == null)
            throw new ArgumentNullException("frame");

        Bed[] beds = new Bed[9];
        bool supportedSize = frame.Width >= 410 && frame.Height >= 690 &&
            Math.Abs((double)frame.Width / frame.Height - (double)ReferenceWidth / ReferenceHeight) < 0.025;
        for (int index = 0; index < beds.Length; index++)
        {
            int x = 239 + index % 3 * 209;
            int y = 597 + index / 3 * 209;
            beds[index] = supportedSize ? InspectBed(frame, index, x, y)
                : new Bed(index, ScalePoint(frame, x - 48, y), State.Unknown, 0);
        }
        return beds;
    }

    internal static bool CropCountChanged(ulong previous, ulong current)
    {
        if (previous == 0 || current == 0)
            return false;

        const int widthShift = SignatureColumns * SignatureRows;
        long previousWidth = (long)(previous >> widthShift);
        long currentWidth = (long)(current >> widthShift);
        if (Math.Abs(previousWidth - currentWidth) >= 5)
            return true;

        ulong difference = (previous ^ current) & SignatureMask;
        int pixelsChanged = 0;
        while (difference != 0 && pixelsChanged < 10)
        {
            difference &= difference - 1;
            pixelsChanged++;
        }
        return pixelsChanged >= 10;
    }

    private static Bed InspectBed(Bitmap frame, int id, int x, int y)
    {
        Point soil = ScalePoint(frame, x - 48, y);
        Rectangle left = new Rectangle(x - 62, y - 13, 28, 29);
        Rectangle right = new Rectangle(x + 35, y - 13, 28, 29);
        Rectangle digit = new Rectangle(x - 19, y - 116, 39, 26);
        Rectangle caption = new Rectangle(x - 27, y - 89, 55, 21);
        bool hasSign = PixelFraction(frame, ScaleRectangle(frame, digit), IsWhite, 1) > 0.012 &&
            PixelFraction(frame, ScaleRectangle(frame, caption), IsWhite, 1) > 0.013;
        Rectangle marker = new Rectangle(x - 18, y - 38, 36, 73);

        if (Fraction(frame, marker, IsRipeGreen) >= 0.09 &&
            (Fraction(frame, left, IsGoldCrop) >= 0.30 || Fraction(frame, right, IsGoldCrop) >= 0.30))
        {
            return new Bed(id, ScalePoint(frame, x, y - 9), State.Ripe, ReadCropCount(frame, digit));
        }

        double dayLeft = Fraction(frame, left, IsDaySoil);
        double dayRight = Fraction(frame, right, IsDaySoil);
        double nightLeft = Fraction(frame, left, IsNightSoil);
        double nightRight = Fraction(frame, right, IsNightSoil);

        if (hasSign && ((dayLeft > 0.18 && dayRight > 0.18) || (nightLeft > 0.18 && nightRight > 0.18)))
        {
            double goldLeft = Fraction(frame, left, IsGoldCrop);
            double goldRight = Fraction(frame, right, IsGoldCrop);
            bool hasVisibleDaySeeds = dayLeft > 0.18 && dayRight > 0.18 &&
                goldLeft >= 0.052 && goldLeft <= 0.25 && goldRight >= 0.052 && goldRight <= 0.25;
            return new Bed(id, soil, hasVisibleDaySeeds ? State.Seeded : State.Growing, 0);
        }

        if (!hasSign && ((dayLeft >= 0.60 && dayRight >= 0.60 &&
            Fraction(frame, left, IsGoldCrop) < 0.065 && Fraction(frame, right, IsGoldCrop) < 0.065) ||
            (nightLeft >= 0.75 && nightRight >= 0.75)))
        {
            return new Bed(id, soil, State.Empty, 0);
        }

        if (id >= 7 && !hasSign && dayLeft < 0.10 && dayRight < 0.10 && nightLeft < 0.10 && nightRight < 0.10 &&
            IsLockedSurface(frame, x, y))
        {
            return new Bed(id, soil, State.Locked, 0);
        }

        return new Bed(id, soil, State.Unknown, 0);
    }

    private static bool IsLockedSurface(Bitmap frame, int x, int y)
    {
        Rectangle upperEdge = new Rectangle(x - 75, y - 21, 25, 12);
        return Fraction(frame, upperEdge, c =>
            (c.R >= 171 && c.G >= 130 && c.B >= 65 && c.B < c.G - 17) ||
            (c.B >= 135 && c.G >= 55 && c.R >= 39 && c.B >= c.R + 42)) >= 0.70;
    }

    private static ulong ReadCropCount(Bitmap frame, Rectangle expectedDigit)
    {
        Rectangle area = ScaleRectangle(frame, expectedDigit);
        int left = area.Right;
        int right = area.Left;
        int top = area.Bottom;
        int bottom = area.Top;
        int white = 0;
        for (int y = area.Top; y < area.Bottom; y++)
        for (int x = area.Left; x < area.Right; x++)
        {
            if (!IsWhite(frame.GetPixel(x, y)))
                continue;
            left = Math.Min(x, left);
            right = Math.Max(x, right);
            top = Math.Min(y, top);
            bottom = Math.Max(y, bottom);
            white++;
        }

        int width = right - left + 1;
        int height = bottom - top + 1;
        int referenceWidth = (int)Math.Round((double)width * ReferenceWidth / frame.Width);
        int referenceHeight = (int)Math.Round((double)height * ReferenceHeight / frame.Height);
        if (white < Math.Max(12, area.Width * area.Height / 52) ||
            referenceWidth < 5 || referenceWidth > 33 || referenceHeight < 9 || referenceHeight > 22)
        {
            return 0;
        }

        ulong signature = (ulong)referenceWidth << (SignatureColumns * SignatureRows);
        for (int row = 0; row < SignatureRows; row++)
        for (int column = 0; column < SignatureColumns; column++)
        {
            int x0 = left + column * width / SignatureColumns;
            int x1 = left + (column + 1) * width / SignatureColumns;
            int y0 = top + row * height / SignatureRows;
            int y1 = top + (row + 1) * height / SignatureRows;
            Rectangle region = Rectangle.FromLTRB(x0, y0, Math.Max(x0 + 1, x1), Math.Max(y0 + 1, y1));
            if (PixelFraction(frame, region, IsWhite, 1) >= 0.39)
                signature |= 1UL << (row * SignatureColumns + column);
        }

        return signature;
    }

    private static double Fraction(Bitmap frame, Rectangle referenceArea, Func<Color, bool> includes)
    {
        return PixelFraction(frame, ScaleRectangle(frame, referenceArea), includes, 2);
    }

    private static double PixelFraction(Bitmap frame, Rectangle area, Func<Color, bool> includes, int step)
    {
        int matched = 0;
        int count = 0;
        for (int y = area.Top; y < area.Bottom; y += step)
        for (int x = area.Left; x < area.Right; x += step)
        {
            if (includes(frame.GetPixel(x, y)))
                matched++;
            count++;
        }
        return count == 0 ? 0 : (double)matched / count;
    }

    private static bool IsWhite(Color c)
    {
        return c.R > 196 && c.G > 196 && c.B > 184 && Math.Abs(c.R - c.B) < 33;
    }

    private static bool IsRipeGreen(Color c)
    {
        return c.G > 135 && c.G > c.R + 48 && c.G > c.B + 50;
    }

    private static bool IsGoldCrop(Color c)
    {
        return c.R > 185 && c.G > 113 && c.G < c.R - 23 && c.B * 2 < c.G;
    }

    private static bool IsDaySoil(Color c)
    {
        return c.R >= 113 && c.R <= 158 && c.G >= 79 && c.G <= 118 && c.B >= 52 && c.B <= 88;
    }

    private static bool IsNightSoil(Color c)
    {
        return c.R >= 18 && c.R <= 58 && c.G >= 24 && c.G <= 65 && c.B >= 49 && c.B <= 110 && c.B >= c.G + 12;
    }

    private static Rectangle ScaleRectangle(Bitmap frame, Rectangle reference)
    {
        Point topLeft = ScalePoint(frame, reference.Left, reference.Top);
        Point bottomRight = ScalePoint(frame, reference.Right, reference.Bottom);
        return Rectangle.FromLTRB(topLeft.X, topLeft.Y, bottomRight.X, bottomRight.Y);
    }

    private static Point ScalePoint(Bitmap frame, int x, int y)
    {
        return new Point((int)Math.Round((double)x * frame.Width / ReferenceWidth),
            (int)Math.Round((double)y * frame.Height / ReferenceHeight));
    }
}
