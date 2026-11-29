using System;
using System.Drawing;

public static class IdleOutpostVisual
{
    private const int MaxSamplesPerAxis = 16;

    public sealed class Template
    {
        internal readonly Rectangle Crop;
        internal readonly Size ReferenceSize;
        internal readonly int[] SampleX;
        internal readonly int[] SampleY;
        internal readonly Color[] Colors;

        internal Template(Rectangle crop, Size referenceSize, int[] sampleX, int[] sampleY, Color[] colors)
        {
            Crop = crop;
            ReferenceSize = referenceSize;
            SampleX = sampleX;
            SampleY = sampleY;
            Colors = colors;
        }

        public Rectangle GetExpectedBounds(Rectangle screenRegion)
        {
            if (screenRegion.Width <= 0 || screenRegion.Height <= 0)
            {
                throw new ArgumentOutOfRangeException("screenRegion");
            }

            int left = ScaleCoordinate(Crop.Left, ReferenceSize.Width, screenRegion.Width);
            int top = ScaleCoordinate(Crop.Top, ReferenceSize.Height, screenRegion.Height);
            int right = ScaleCoordinate(Crop.Right, ReferenceSize.Width, screenRegion.Width);
            int bottom = ScaleCoordinate(Crop.Bottom, ReferenceSize.Height, screenRegion.Height);

            left = Math.Min(left, screenRegion.Width - 1);
            top = Math.Min(top, screenRegion.Height - 1);
            return new Rectangle(
                checked(screenRegion.X + left),
                checked(screenRegion.Y + top),
                Math.Max(1, right - left),
                Math.Max(1, bottom - top));
        }
    }

    public sealed class Match
    {
        internal Match(bool found, Rectangle bounds, double similarity)
        {
            Found = found;
            Bounds = bounds;
            Similarity = similarity;
        }

        public bool Found { get; private set; }
        public Rectangle Bounds { get; private set; }
        public double Similarity { get; private set; }
    }

    public static Template CreateTemplate(Bitmap referenceImage, Rectangle crop)
    {
        if (referenceImage == null)
        {
            throw new ArgumentNullException("referenceImage");
        }

        if (crop.Width <= 0 || crop.Height <= 0 || crop.X < 0 || crop.Y < 0 ||
            crop.X > referenceImage.Width - crop.Width || crop.Y > referenceImage.Height - crop.Height)
        {
            throw new ArgumentOutOfRangeException("crop");
        }

        int[] sampleX = CreateSampleCoordinates(crop.Width);
        int[] sampleY = CreateSampleCoordinates(crop.Height);
        Color[] colors = new Color[sampleX.Length * sampleY.Length];
        int index = 0;
        foreach (int y in sampleY)
        {
            foreach (int x in sampleX)
            {
                colors[index++] = referenceImage.GetPixel(crop.X + x, crop.Y + y);
            }
        }

        return new Template(crop, referenceImage.Size, sampleX, sampleY, colors);
    }

    public static Match Find(
        Bitmap screen,
        Template template,
        Rectangle expectedBounds,
        int maxOffset = 6,
        int pixelTolerance = 30,
        double minimumSimilarity = 0.85)
    {
        if (screen == null)
        {
            throw new ArgumentNullException("screen");
        }

        if (template == null)
        {
            throw new ArgumentNullException("template");
        }

        if (expectedBounds.Width <= 0 || expectedBounds.Height <= 0)
        {
            throw new ArgumentOutOfRangeException("expectedBounds");
        }

        if (maxOffset < 0)
        {
            throw new ArgumentOutOfRangeException("maxOffset");
        }

        if (pixelTolerance < 1 || pixelTolerance > 255)
        {
            throw new ArgumentOutOfRangeException("pixelTolerance");
        }

        if (double.IsNaN(minimumSimilarity) || minimumSimilarity < 0 || minimumSimilarity > 1)
        {
            throw new ArgumentOutOfRangeException("minimumSimilarity");
        }

        int firstX = (int)Math.Max(0, (long)expectedBounds.X - maxOffset);
        int firstY = (int)Math.Max(0, (long)expectedBounds.Y - maxOffset);
        int lastX = (int)Math.Min(screen.Width - expectedBounds.Width, (long)expectedBounds.X + maxOffset);
        int lastY = (int)Math.Min(screen.Height - expectedBounds.Height, (long)expectedBounds.Y + maxOffset);

        if (firstX > lastX || firstY > lastY)
        {
            return new Match(false, Rectangle.Empty, 0);
        }

        int[] sampleX = ScaleSampleCoordinates(template.SampleX, template.Crop.Width, expectedBounds.Width);
        int[] sampleY = ScaleSampleCoordinates(template.SampleY, template.Crop.Height, expectedBounds.Height);
        double[] scores = new double[256];
        for (int difference = 0; difference < scores.Length; difference++)
        {
            // Small color shifts retain most of their score. Larger shifts taper to zero.
            scores[difference] = difference <= pixelTolerance
                ? 1.0 - 0.15 * difference / pixelTolerance
                : Math.Max(0, 0.85 * (1.0 - (difference - pixelTolerance) / (2.0 * pixelTolerance)));
        }

        Rectangle bestBounds = Rectangle.Empty;
        double bestSimilarity = -1;
        long bestDistance = long.MaxValue;
        for (int y = firstY; y <= lastY; y++)
        {
            for (int x = firstX; x <= lastX; x++)
            {
                double sum = 0;
                int index = 0;
                foreach (int sampleOffsetY in sampleY)
                {
                    foreach (int sampleOffsetX in sampleX)
                    {
                        Color actual = screen.GetPixel(x + sampleOffsetX, y + sampleOffsetY);
                        Color reference = template.Colors[index++];
                        int difference = Math.Max(
                            Math.Abs(actual.R - reference.R),
                            Math.Max(Math.Abs(actual.G - reference.G), Math.Abs(actual.B - reference.B)));
                        sum += scores[difference];
                    }
                }

                double similarity = sum / template.Colors.Length;
                long dx = (long)x - expectedBounds.X;
                long dy = (long)y - expectedBounds.Y;
                long distance = dx * dx + dy * dy;
                if (similarity > bestSimilarity || (similarity == bestSimilarity && distance < bestDistance))
                {
                    bestSimilarity = similarity;
                    bestDistance = distance;
                    bestBounds = new Rectangle(x, y, expectedBounds.Width, expectedBounds.Height);
                }
            }
        }

        const double roundingTolerance = 1e-12;
        return new Match(bestSimilarity + roundingTolerance >= minimumSimilarity, bestBounds, bestSimilarity);
    }

    private static int[] CreateSampleCoordinates(int length)
    {
        int[] samples = new int[Math.Min(length, MaxSamplesPerAxis)];
        for (int index = 0; index < samples.Length; index++)
        {
            samples[index] = (int)(((2L * index + 1) * length) / (2 * samples.Length));
        }

        return samples;
    }

    private static int[] ScaleSampleCoordinates(int[] samples, int referenceLength, int screenLength)
    {
        int[] scaled = new int[samples.Length];
        for (int index = 0; index < samples.Length; index++)
        {
            scaled[index] = (int)(((2L * samples[index] + 1) * screenLength) / (2L * referenceLength));
        }

        return scaled;
    }

    private static int ScaleCoordinate(int coordinate, int referenceLength, int screenLength)
    {
        return (int)Math.Round((double)coordinate * screenLength / referenceLength, MidpointRounding.AwayFromZero);
    }
}
