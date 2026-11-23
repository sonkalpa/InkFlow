using InkFlow.Core;
using InkFlow.Documents;

namespace Storage.Tests;

/// <summary>
/// The page must never crop saved handwriting. These cover the legacy case where
/// the ink surface filled the window, so strokes can sit outside a page's stored
/// (Letter/A4) size.
/// </summary>
public class PageGeometryTests
{
    private static Stroke StrokeAt(double x0, double y0, double x1, double y1, double width = 4)
    {
        var stroke = new Stroke
        {
            BaseWidth = width,
            Points =
            {
                new StrokePoint(x0, y0, 0.8, 0),
                new StrokePoint(x1, y1, 0.8, 10),
            },
        };
        stroke.RecomputeBounds(width * 1.5 + 4);
        return stroke;
    }

    [Fact]
    public void Empty_page_keeps_its_stored_size()
    {
        var page = new Page { Size = PageSize.A4 };

        Assert.Equal(PageSize.A4, PageGeometry.SizeThatFitsInk(page));
    }

    [Fact]
    public void Ink_inside_the_page_does_not_change_it()
    {
        var page = new Page { Size = PageSize.Letter };
        page.Strokes.Add(StrokeAt(100, 100, 400, 500));

        Assert.Equal(PageSize.Letter, PageGeometry.SizeThatFitsInk(page));
    }

    [Fact]
    public void Ink_past_the_right_edge_grows_width_and_keeps_height()
    {
        var page = new Page { Size = PageSize.Letter };
        page.Strokes.Add(StrokeAt(100, 100, 1900, 500));

        PageSize size = PageGeometry.SizeThatFitsInk(page);

        Assert.Equal(PageSize.Letter.Height, size.Height);
        Assert.True(size.Width > 1900, $"expected the page to widen past the stroke, got {size.Width}");
        Assert.True(size.Width <= 1900 + PageGeometry.InkMargin + 16);
    }

    [Fact]
    public void Ink_past_the_bottom_edge_grows_height()
    {
        var page = new Page { Size = PageSize.Letter };
        page.Strokes.Add(StrokeAt(100, 100, 400, 1400));

        PageSize size = PageGeometry.SizeThatFitsInk(page);

        Assert.Equal(PageSize.Letter.Width, size.Width);
        Assert.True(size.Height > 1400);
    }

    [Fact]
    public void Grown_page_contains_every_stroke_bound()
    {
        var page = new Page { Size = PageSize.Letter };
        page.Strokes.Add(StrokeAt(10, 20, 1910, 900));
        page.Strokes.Add(StrokeAt(20, 30, 500, 1400));

        PageSize size = PageGeometry.SizeThatFitsInk(page);

        foreach (Stroke stroke in page.Strokes)
        {
            Assert.True(size.Width >= stroke.Bounds.X1, "page must not clip ink horizontally");
            Assert.True(size.Height >= stroke.Bounds.Y1, "page must not clip ink vertically");
        }
    }

    [Fact]
    public void Tiny_stored_sizes_are_raised_to_the_minimum()
    {
        var page = new Page { Size = new PageSize(1, 1) };

        var size = PageGeometry.SizeThatFitsInk(page);

        Assert.Equal(PageGeometry.MinimumSide, size.Width);
        Assert.Equal(PageGeometry.MinimumSide, size.Height);
    }

    [Fact]
    public void Invalid_stored_sizes_fall_back_to_the_minimum()
    {
        var page = new Page { Size = new PageSize(double.NaN, 0) };

        var size = PageGeometry.SizeThatFitsInk(page);

        Assert.Equal(PageGeometry.MinimumSide, size.Width);
        Assert.Equal(PageGeometry.MinimumSide, size.Height);
    }
}
