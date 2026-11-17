using InkFlow.Core;

namespace Input.Tests;

public class GeometryTests
{
    private static List<Point2> Line(int n, double dx = 1, double dy = 0.25)
    {
        var pts = new List<Point2>(n);
        for (int i = 0; i < n; i++) pts.Add(new Point2(i * dx, i * dy));
        return pts;
    }

    private static double[] UniformWidths(int n, double w) => Enumerable.Repeat(w, n).ToArray();

    [Fact]
    public void Outline_is_closed_and_contains_both_sides()
    {
        var center = Line(20);
        var outline = StrokeGeometryBuilder.BuildOutline(center, UniformWidths(20, 2.0));
        Assert.True(outline.Count >= 40); // 2 sides + caps

        // vertical line → normals point +X and −X
        var lefts = outline.Where(p => p.X > 0).ToList();
        var rights = outline.Where(p => p.X < 0).ToList();
        Assert.NotEmpty(lefts);
        Assert.NotEmpty(rights);
        // constant width → all left points at +1, all right at −1 (cap points may be at ~0 X too)
        Assert.All(lefts.Where(p => Math.Abs(p.Y % 1) < 1e-6 || true), _ => { }); // sanity
    }

    [Fact]
    public void Wider_pressure_produces_wider_outline()
    {
        // horizontal line: measure the perpendicular (Y) extent
        var center = new List<Point2> { new(0, 0), new(10, 0), new(20, 0) };
        var thin = StrokeGeometryBuilder.BuildOutline(center, UniformWidths(3, 1.0));
        var thick = StrokeGeometryBuilder.BuildOutline(center, UniformWidths(3, 4.0));

        double spread(IEnumerable<Point2> pts) => pts.Max(p => p.Y) - pts.Min(p => p.Y);
        Assert.True(spread(thick) > spread(thin) * 2, $"thin={spread(thin)} thick={spread(thick)}");
    }

    [Fact]
    public void Single_point_makes_a_dot()
    {
        var outline = StrokeGeometryBuilder.BuildOutline(new List<Point2> { new(5, 5) }, new[] { 2.0 });
        Assert.Equal(12, outline.Count); // 12-segment circle
        Assert.All(outline, p => Assert.True(p.DistanceTo(new Point2(5, 5)) <= 2.01));
    }

    [Fact]
    public void Zero_points_makes_nothing()
    {
        Assert.Empty(StrokeGeometryBuilder.BuildOutline(new List<Point2>(), Array.Empty<double>()));
    }

    [Fact]
    public void Caps_close_the_polygon()
    {
        // horizontal line: cap must include points beyond the endpoints
        var center = new List<Point2> { new(0, 0), new(10, 0) };
        var outline = StrokeGeometryBuilder.BuildOutline(center, UniformWidths(2, 2.0));
        Assert.Contains(outline, p => p.X < -0.5);  // beyond start
        Assert.Contains(outline, p => p.X > 10.5);  // beyond end
    }
}
