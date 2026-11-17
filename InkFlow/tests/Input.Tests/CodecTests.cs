using InkFlow.Core;
using InkFlow.Core.Serialization;

namespace Input.Tests;

public class CodecTests
{
    private static Stroke MakeStroke(ulong id, int n, BrushKind kind = BrushKind.FineTip)
    {
        var s = new Stroke
        {
            Id = id,
            Brush = kind,
            Color = new RgbaColor(120, 30, 200, 255),
            BaseWidth = 3.5,
            Opacity = 0.8,
        };
        for (int i = 0; i < n; i++)
            s.Points.Add(new StrokePoint(i * 1.5, i * i * 0.01, 0.25 + 0.5 * i / (double)Math.Max(1, n - 1), i * 1000));
        s.RecomputeBounds(5);
        return s;
    }

    [Fact]
    public void Round_trip_preserves_all_data()
    {
        var original = new List<Stroke>
        {
            MakeStroke(1, 40),
            MakeStroke(2, 3, BrushKind.Fountain),
            MakeStroke(3, 1, BrushKind.Highlighter),
        };

        byte[] bytes = StrokeCodec.Encode(original);
        var decoded = StrokeCodec.Decode(bytes);

        Assert.Equal(original.Count, decoded.Count);
        for (int i = 0; i < original.Count; i++)
        {
            var a = original[i];
            var b = decoded[i];
            Assert.Equal(a.Id, b.Id);
            Assert.Equal(a.Brush, b.Brush);
            Assert.Equal(a.Color, b.Color);
            Assert.Equal(a.BaseWidth, b.BaseWidth, 2);
            Assert.Equal(a.Opacity, b.Opacity, 2);
            Assert.Equal(a.Points.Count, b.Points.Count);
            for (int p = 0; p < a.Points.Count; p++)
            {
                Assert.Equal(a.Points[p].X, b.Points[p].X, 2);
                Assert.Equal(a.Points[p].Y, b.Points[p].Y, 2);
                // pressure is quantized to 1/255 in the stream
                Assert.True(Math.Abs(a.Points[p].Pressure - b.Points[p].Pressure) < 1.0 / 255 + 1e-6,
                    $"pressure mismatch: {a.Points[p].Pressure} vs {b.Points[p].Pressure}");
            }
        }
    }

    [Fact]
    public void Empty_list_encodes_and_decodes()
    {
        var decoded = StrokeCodec.Decode(StrokeCodec.Encode(new List<Stroke>()));
        Assert.Empty(decoded);
    }

    [Fact]
    public void Rejects_corrupt_stream()
    {
        Assert.Throws<InvalidDataException>(() => StrokeCodec.Decode(new byte[] { 1, 2, 3 }));
    }

    [Fact]
    public void Size_is_compact()
    {
        // ~9 bytes/point target
        byte[] bytes = StrokeCodec.Encode(new[] { MakeStroke(1, 1000) });
        Assert.True(bytes.Length < 10_000, $"encoded {bytes.Length} bytes for 1000 points");
    }
}
