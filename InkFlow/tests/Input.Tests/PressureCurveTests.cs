using InkFlow.Core;

namespace Input.Tests;

public class PressureCurveTests
{
    private static InputSettings Settings(double gamma = 1, double min = 0, double max = 1, bool enabled = true) =>
        new() { PressureEnabled = enabled, Curve = gamma == 1 ? PressureCurveKind.Linear : PressureCurveKind.Gamma, Gamma = gamma, MinPressure = min, MaxPressure = max };

    [Fact]
    public void Linear_is_identity()
    {
        Assert.Equal(0.0, PressureCurve.Apply(0.0, Settings()), 6);
        Assert.Equal(0.5, PressureCurve.Apply(0.5, Settings()), 6);
        Assert.Equal(1.0, PressureCurve.Apply(1.0, Settings()), 6);
    }

    [Fact]
    public void Clamps_out_of_range_input()
    {
        Assert.Equal(0.0, PressureCurve.Apply(-0.4, Settings()), 6);
        Assert.Equal(1.0, PressureCurve.Apply(1.7, Settings()), 6);
    }

    [Fact]
    public void Gamma_lightens_light_presses_when_gt1()
    {
        Assert.True(PressureCurve.Apply(0.3, Settings(gamma: 2)) < 0.3);
        Assert.True(PressureCurve.Apply(0.3, Settings(gamma: 0.5)) > 0.3);
    }

    [Fact]
    public void MinMax_remaps_range()
    {
        var s = Settings(min: 0.2, max: 0.8);
        Assert.Equal(0.2, PressureCurve.Apply(0.0, s), 6);
        Assert.Equal(0.8, PressureCurve.Apply(1.0, s), 6);
        Assert.Equal(0.5, PressureCurve.Apply(0.5, s), 6);
    }

    [Fact]
    public void Disabled_pressure_means_full()
    {
        Assert.Equal(1.0, PressureCurve.Apply(0.1, Settings(enabled: false)), 6);
    }

    [Fact]
    public void Brush_width_mapping_is_monotonic_and_positive()
    {
        var kinds = Enum.GetValues<BrushKind>();
        foreach (var k in kinds)
        {
            double last = 0;
            for (double p = 0; p <= 1.0001; p += 0.1)
            {
                double w = BrushWidth.For(k, 3.0, p);
                Assert.True(w > 0, $"{k} width must be positive");
                Assert.True(w >= last - 1e-9, $"{k} width must be monotonic");
                last = w;
            }
        }
    }

    [Fact]
    public void Highlighter_ignores_pressure()
    {
        Assert.Equal(BrushWidth.For(BrushKind.Highlighter, 18, 0.1),
                     BrushWidth.For(BrushKind.Highlighter, 18, 1.0));
    }
}
