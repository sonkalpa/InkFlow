using InkFlow.Core;

namespace InkFlow.Documents;

/// <summary>Page background templates. Renderers live in M2 task 2.4; the model is fixed now.</summary>
public enum PageTemplate : byte
{
    Blank = 0,
    Ruled = 1,
    CollegeRuled = 2,
    Graph = 3,
    DotGrid = 4,
    Cornell = 5,
    Music = 6,
    Planner = 7,
}

/// <summary>Page size in DIU (device-independent units). Mutable values, cheap struct.</summary>
public readonly record struct PageSize(double Width, double Height)
{
    /// <summary>US Letter at 96 DPI — the default for new pages.</summary>
    public static readonly PageSize Letter = new(816, 1056);
    public static readonly PageSize A4 = new(794, 1123);
}

/// <summary>A single page of ink. Strokes are always retained as vectors.</summary>
public sealed class Page
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = "Page";
    public PageSize Size { get; set; } = PageSize.Letter;
    public PageTemplate Template { get; set; } = PageTemplate.Ruled;
    public RgbaColor Background { get; set; } = new(255, 255, 254, 255);
    public List<Stroke> Strokes { get; set; } = new();
    public DateTimeOffset CreatedUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset ModifiedUtc { get; set; } = DateTimeOffset.UtcNow;
}
