using InkFlow.Core;
using InkFlow.Documents;
using InkFlow.Documents.Serialization;

namespace Storage.Tests;

public class PageCodecTests
{
    private static Stroke MakeStroke(ulong id, int points)
    {
        var s = new Stroke
        {
            Id = id,
            Brush = BrushKind.Fountain,
            Color = new RgbaColor(200, 40, 40, 230),
            BaseWidth = 3.25,
            Opacity = 0.9,
        };
        for (int i = 0; i < points; i++)
            s.Points.Add(new StrokePoint(10 + i * 2.5, 20 + i * 1.5, i % 2 == 0 ? 0.8 : 0.3, i * 100));
        s.RecomputeBounds(2);
        return s;
    }

    [Fact]
    public void RoundTrips_AllPageMetadata()
    {
        var page = new Page
        {
            Title = "Lecture — wave optics",
            Template = PageTemplate.DotGrid,
            Size = new PageSize(794, 1123),
            Background = new RgbaColor(250, 248, 240, 255),
        };
        page.Strokes.Add(MakeStroke(1, 5));
        page.Strokes.Add(MakeStroke(2, 120));

        Page decoded = PageCodec.Decode(PageCodec.Encode(page));

        Assert.Equal(page.Id, decoded.Id);
        Assert.Equal(page.Title, decoded.Title);
        Assert.Equal(page.Template, decoded.Template);
        Assert.Equal(page.Size, decoded.Size);
        Assert.Equal(page.Background, decoded.Background);
        Assert.Equal(page.CreatedUtc.ToUnixTimeMilliseconds(), decoded.CreatedUtc.ToUnixTimeMilliseconds());
        Assert.Equal(page.ModifiedUtc.ToUnixTimeMilliseconds(), decoded.ModifiedUtc.ToUnixTimeMilliseconds());
    }

    [Fact]
    public void RoundTrips_StrokesWithPressureAndBounds()
    {
        var page = new Page();
        page.Strokes.Add(MakeStroke(77, 50));

        Page decoded = PageCodec.Decode(PageCodec.Encode(page));

        Stroke s = decoded.Strokes[0];
        Assert.Equal(77ul, s.Id);
        Assert.Equal(BrushKind.Fountain, s.Brush);
        Assert.Equal(new RgbaColor(200, 40, 40, 230), s.Color);
        Assert.Equal(50, s.Points.Count);
        Assert.Equal(0.8, s.Points[0].Pressure, 2);
        Assert.False(s.Bounds.IsEmpty);
    }

    [Fact]
    public void Rejects_GarbageAndForeignData()
    {
        Assert.ThrowsAny<Exception>(() => PageCodec.Decode(new byte[] { 1, 2, 3, 4 }));
        Assert.Throws<InvalidDataException>(() => PageCodec.Decode("INK3"u8.ToArray()));
    }
}
