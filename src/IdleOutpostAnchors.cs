using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;

internal sealed class IdleOutpostAnchors
{
    private const int ReferenceWidth = 824;
    private const int ReferenceHeight = 1389;
    private const int SearchOffset = 6;

    private readonly string referenceFolder;
    private readonly Dictionary<string, IdleOutpostVisual.Template> templates =
        new Dictionary<string, IdleOutpostVisual.Template>(StringComparer.Ordinal);

    internal IdleOutpostAnchors(string referenceFolder = null)
    {
        this.referenceFolder = referenceFolder;
    }

    internal void Add(string key, string fileStem, int x, int y, int width, int height)
    {
        if (String.IsNullOrWhiteSpace(fileStem) || Path.GetFileName(fileStem) != fileStem)
            throw new ArgumentException("Provide the name of a reference image without its extension.", "fileStem");

        string name = fileStem + ".jpg";
        using (Stream stream = OpenReference(name))
        using (Bitmap image = new Bitmap(stream))
        {
            if (image.Width != ReferenceWidth || image.Height != ReferenceHeight)
                throw new InvalidDataException("Unexpected reference image dimensions: " + name);
            templates.Add(key, IdleOutpostVisual.CreateTemplate(image, new Rectangle(x, y, width, height)));
        }
    }

    internal IdleOutpostVisual.Match Match(string key, Bitmap frame, int maxOffset = 6, double threshold = 0.83)
    {
        IdleOutpostVisual.Template template = templates[key];
        Rectangle bounds = template.GetExpectedBounds(new Rectangle(Point.Empty, frame.Size));
        return IdleOutpostVisual.Find(frame, template, bounds, maxOffset, minimumSimilarity: threshold);
    }

    // The range is the inclusive top edge of the anchor in reference-image coordinates.
    internal IdleOutpostVisual.Match FindAlongY(string key, Bitmap frame, int minY, int maxY, double threshold = 0.90)
    {
        if (minY < 0 || maxY < minY || maxY >= ReferenceHeight)
            throw new ArgumentOutOfRangeException("minY", "The search range must be inside the reference image.");

        IdleOutpostVisual.Template template = templates[key];
        Rectangle bounds = template.GetExpectedBounds(new Rectangle(Point.Empty, frame.Size));
        int first = ScaleY(minY, frame.Height);
        int last = Math.Min(ScaleY(maxY, frame.Height), frame.Height - bounds.Height);
        if (first > last)
            return new IdleOutpostVisual.Match(false, Rectangle.Empty, 0);

        // The cropped band limits the vertical search without reducing horizontal tolerance at its edges.
        Rectangle bandBounds = new Rectangle(0, first, frame.Width, last - first + bounds.Height);
        IdleOutpostVisual.Match best = null;
        using (Bitmap band = frame.Clone(bandBounds, frame.PixelFormat))
        {
            for (int start = 0; start <= last - first; start += SearchOffset * 2 + 1)
            {
                bounds.Y = start + SearchOffset;
                IdleOutpostVisual.Match candidate = IdleOutpostVisual.Find(
                    band, template, bounds, SearchOffset, minimumSimilarity: threshold);
                if (best == null || candidate.Similarity > best.Similarity)
                    best = candidate;
                if (best.Similarity >= 1.0 - 1e-12)
                    break;
            }
        }

        Rectangle located = best.Bounds;
        located.Offset(0, first);
        return new IdleOutpostVisual.Match(best.Found, located, best.Similarity);
    }

    private Stream OpenReference(string name)
    {
        Stream embedded = typeof(IdleOutpostAnchors).Assembly.GetManifestResourceStream(name);
        if (embedded != null)
            return embedded;

        if (referenceFolder != null)
            return File.OpenRead(Path.Combine(referenceFolder, name));

        throw new FileNotFoundException("Missing game reference image: " + name, name);
    }

    private static int ScaleY(int y, int frameHeight)
    {
        return (int)Math.Round((double)y * frameHeight / ReferenceHeight, MidpointRounding.AwayFromZero);
    }

}
