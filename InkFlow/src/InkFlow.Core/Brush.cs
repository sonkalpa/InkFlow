namespace InkFlow.Core;

public enum BrushKind : byte
{
    FineTip = 0,
    Ballpoint = 1,
    Fountain = 2,
    Pencil = 3,
    Highlighter = 4,
    BrushPen = 5,
    Marker = 6,
}

/// <summary>
/// The brush the user currently draws with (kind + user modifiers).
/// Pressure affects only width in M1; opacity is uniform per stroke.
/// </summary>
public sealed class ActiveBrush
{
    public BrushKind Kind { get; set; } = BrushKind.FineTip;
    public RgbaColor Color { get; set; } = new(25, 25, 30, 255);
    public double Thickness { get; set; } = 3.0;   // DIU at full pressure
    public double Opacity { get; set; } = 1.0;

    /// <summary>Creates the vector stroke record for a finished gesture.</summary>
    public Stroke ToStroke(List<StrokePoint> points)
    {
        var s = new Stroke
        {
            Brush = Kind,
            Color = Color,
            BaseWidth = Thickness,
            Opacity = Opacity,
            Points = points,
        };
        s.RecomputeBounds(Thickness * 1.5 + 4);
        return s;
    }

    /// <summary>Width (DIU) for a given normalized pressure 0..1.</summary>
    public double WidthFor(double pressure) => BrushWidth.For(Kind, Thickness, pressure);
}

/// <summary>Shared pressure→width profile so live and committed rendering always match.</summary>
public static class BrushWidth
{
    public static double For(BrushKind kind, double thickness, double pressure)
    {
        double f = kind switch
        {
            BrushKind.FineTip => 0.30 + 0.70 * pressure,
            BrushKind.Ballpoint => 0.80 + 0.20 * pressure,
            BrushKind.Fountain => 0.12 + 0.88 * Math.Pow(Math.Clamp(pressure, 0, 1), 0.75),
            BrushKind.Pencil => 0.40 + 0.60 * pressure,
            BrushKind.Highlighter => 1.0,                   // constant, wide
            BrushKind.BrushPen => 0.08 + 0.92 * pressure,
            _ => 0.6 + 0.4 * pressure,
        };
        return Math.Max(0.6, thickness * f);
    }
}

public static class BrushCatalog
{
    public static IEnumerable<ActiveBrush> Defaults()
    {
        yield return new ActiveBrush { Kind = BrushKind.FineTip, Color = new(25, 25, 30, 255), Thickness = 3.0 };
        yield return new ActiveBrush { Kind = BrushKind.Ballpoint, Color = new(20, 60, 160, 255), Thickness = 2.5 };
        yield return new ActiveBrush { Kind = BrushKind.Fountain, Color = new(15, 15, 40, 255), Thickness = 4.0 };
        yield return new ActiveBrush { Kind = BrushKind.Pencil, Color = new(60, 60, 60, 255), Thickness = 3.0 };
        yield return new ActiveBrush { Kind = BrushKind.Highlighter, Color = new(255, 220, 0, 90), Thickness = 18.0, Opacity = 0.45 };
    }
}
