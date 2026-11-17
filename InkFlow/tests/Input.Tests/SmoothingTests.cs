using InkFlow.Core;

namespace Input.Tests;

public class SmoothingTests
{
    [Fact]
    public void Sample_preserves_first_and_last_point()
    {
        var pts = new List<StrokePoint>
        {
            new(0, 0, 0.2, 0), new(5, 3, 0.5, 0), new(10, 0, 0.9, 0), new(15, -2, 0.4, 0),
        };
        var (samples, pressures) = CatmullRom.Sample(pts, 4);
        Assert.Equal(new Point2(0, 0), samples[0]);
        Assert.Equal(new Point2(15, -2), samples[^1]);
        Assert.Equal(samples.Count, pressures.Length);
    }

    [Fact]
    public void Sample_densifies()
    {
        var pts = new List<StrokePoint>();
        for (int i = 0; i < 10; i++) pts.Add(new StrokePoint(i * 10, 0, 0.5, 0));
        var (samples, _) = CatmullRom.Sample(pts, 4);
        Assert.Equal((pts.Count - 1) * 4 + 1, samples.Count);
    }

    [Fact]
    public void Pressure_interpolates_between_samples()
    {
        var pts = new List<StrokePoint>
        {
            new(0, 0, 0.0, 0), new(10, 0, 1.0, 0),
        };
        var (_, pressures) = CatmullRom.Sample(pts, 4);
        Assert.Equal(0.0, pressures[0], 6);
        Assert.Equal(1.0, pressures[^1], 6);
        Assert.True(pressures.Zip(pressures.Skip(1)).All(pair => pair.Second >= pair.First));
    }

    [Fact]
    public void Stabilizer_follows_input()
    {
        var s = new ExponentialStabilizer { Strength = 0.5 };
        var a = s.Filter(new Point2(0, 0));
        var b = s.Filter(new Point2(10, 0)); // should be halfway-ish, and lag behind
        Assert.Equal(0, a.X);
        Assert.InRange(b.X, 4.0, 6.0);

        // converges toward target
        var c = s.Filter(new Point2(10, 0));
        var d = s.Filter(new Point2(10, 0));
        Assert.True(d.X > c.X && d.X <= 10);
    }

    [Fact]
    public void Stabilizer_first_point_is_exact()
    {
        var s = new ExponentialStabilizer { Strength = 0.9 };
        Assert.Equal(new Point2(42, 7), s.Filter(new Point2(42, 7)));
    }
}
