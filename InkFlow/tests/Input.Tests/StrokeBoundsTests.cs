using InkFlow.Core;

namespace Input.Tests;

/// <summary>
/// Regression tests for the struct-copy bug that left every stroke's Bounds
/// empty and made committed strokes disappear from the page cache.
/// </summary>
public class StrokeBoundsTests
{
    [Fact]
    public void RecomputeBounds_produces_correct_box()
    {
        var s = new Stroke { BaseWidth = 2 };
        s.Points.Add(new StrokePoint(10, 20, 0.5, 0));
        s.Points.Add(new StrokePoint(40, 25, 0.8, 1));
        s.Points.Add(new StrokePoint(-5, 60, 0.2, 2));
        s.RecomputeBounds(3);

        Assert.Equal(-8, s.Bounds.X0, 6);
        Assert.Equal(17, s.Bounds.Y0, 6);
        Assert.Equal(43, s.Bounds.X1, 6);
        Assert.Equal(63, s.Bounds.Y1, 6);
        Assert.False(s.Bounds.IsEmpty);
    }

    [Fact]
    public void Stroke_intersects_other_boxes_after_bounds()
    {
        var s = new Stroke { BaseWidth = 2 };
        s.Points.Add(new StrokePoint(0, 0, 1, 0));
        s.Points.Add(new StrokePoint(50, 0, 1, 0));
        s.RecomputeBounds(2);

        var eraser = new Box(45, -5, 55, 5);
        Assert.True(s.Bounds.Intersects(eraser));

        var far = new Box(200, 200, 210, 210);
        Assert.False(s.Bounds.Intersects(far));
    }

    [Fact]
    public void Brush_ToStroke_bounds_are_not_empty()
    {
        var brush = new ActiveBrush { Kind = BrushKind.FineTip, Thickness = 3 };
        var pts = new List<StrokePoint>
        {
            new(100, 100, 0.5, 0), new(120, 105, 0.6, 1), new(140, 110, 0.7, 2),
        };
        var stroke = brush.ToStroke(pts);
        Assert.False(stroke.Bounds.IsEmpty);
        Assert.True(stroke.Bounds.Width > 30);
    }
}
