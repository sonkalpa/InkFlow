namespace InkFlow.Core;

/// <summary>2D point in DIU (device-independent units). WPF-free on purpose.</summary>
public readonly record struct Point2(double X, double Y)
{
    public double DistanceTo(Point2 o) { double dx = X - o.X, dy = Y - o.Y; return Math.Sqrt(dx * dx + dy * dy); }
}

/// <summary>Axis-aligned box (mutable for cheap accumulation).</summary>
public struct Box
{
    public double X0, Y0, X1, Y1;

    public static readonly Box Empty = new()
    { X0 = double.PositiveInfinity, Y0 = double.PositiveInfinity, X1 = double.NegativeInfinity, Y1 = double.NegativeInfinity };

    public Box(double x0, double y0, double x1, double y1) { X0 = x0; Y0 = y0; X1 = x1; Y1 = y1; }

    public bool IsEmpty => X0 > X1;
    public double Width => X1 - X0;
    public double Height => Y1 - Y0;

    public static Box FromPoint(Point2 p) => new(p.X, p.Y, p.X, p.Y);

    public void Expand(Point2 p)
    {
        if (p.X < X0) X0 = p.X;
        if (p.Y < Y0) Y0 = p.Y;
        if (p.X > X1) X1 = p.X;
        if (p.Y > Y1) Y1 = p.Y;
    }

    public void Inflate(double d) { X0 -= d; Y0 -= d; X1 += d; Y1 += d; }

    public bool Intersects(Box o) =>
        !IsEmpty && !o.IsEmpty && X0 <= o.X1 && o.X0 <= X1 && Y0 <= o.Y1 && o.Y0 <= Y1;

    public static Box Union(Box a, Box b) => new(
        Math.Min(a.X0, b.X0), Math.Min(a.Y0, b.Y0), Math.Max(a.X1, b.X1), Math.Max(a.Y1, b.Y1));
}

/// <summary>Simple sRGB color, WPF-free.</summary>
public readonly record struct RgbaColor(byte R, byte G, byte B, byte A)
{
    public static RgbaColor FromRgb(byte r, byte g, byte b) => new(r, g, b, 255);
}

/// <summary>A single input sample of the pen.</summary>
public readonly record struct StrokePoint(double X, double Y, double Pressure, long TimestampUs);

/// <summary>A completed vector stroke. Always retained — ink is never flattened.</summary>
public sealed class Stroke
{
    public ulong Id { get; set; }
    public BrushKind Brush { get; set; } = BrushKind.FineTip;
    public RgbaColor Color { get; set; } = new(30, 30, 30, 255);
    public double BaseWidth { get; set; } = 2.5;      // DIU
    public double Opacity { get; set; } = 1.0;        // 0..1
    public List<StrokePoint> Points { get; set; } = new();
    public Box Bounds { get; set; } = Box.Empty;

    public void RecomputeBounds(double inflate)
    {
        var b = Box.Empty;
        foreach (var p in Points) b.Expand(new Point2(p.X, p.Y));
        b.Inflate(inflate);
        Bounds = b;   // must assign — Box is a mutable struct, so Expand on the property would mutate a copy
    }
}
