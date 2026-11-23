using InkFlow.Core;

namespace InkFlow.Documents;

/// <summary>
/// Page bounds helpers. A page has a fixed paper size; ink coordinates are only
/// meaningful inside it. Older builds let the ink surface fill the window, so
/// pages from those builds can hold strokes outside the stored page size — the
/// paper may grow to contain them, but the ink itself is never moved or scaled.
/// </summary>
public static class PageGeometry
{
    /// <summary>Smallest page side accepted from storage.</summary>
    public const double MinimumSide = 240;

    /// <summary>Free paper kept around the outermost ink when a page grows.</summary>
    public const double InkMargin = 32;

    /// <summary>
    /// Returns the page size that can show every stroke: the stored size, grown
    /// on the right/bottom if the ink bounds reach past it. Never shrinks.
    /// </summary>
    public static PageSize SizeThatFitsInk(Page page)
    {
        ArgumentNullException.ThrowIfNull(page);

        double width = SaneSide(page.Size.Width);
        double height = SaneSide(page.Size.Height);

        Box ink = Box.Empty;
        foreach (Stroke stroke in page.Strokes)
            ink = Box.Union(ink, stroke.Bounds);

        if (ink.IsEmpty) return new PageSize(width, height);

        return new PageSize(
            Math.Max(width, Math.Ceiling(ink.X1 + InkMargin)),
            Math.Max(height, Math.Ceiling(ink.Y1 + InkMargin)));
    }

    private static double SaneSide(double value) =>
        double.IsFinite(value) && value >= MinimumSide ? value : MinimumSide;
}
