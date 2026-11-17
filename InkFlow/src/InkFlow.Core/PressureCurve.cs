namespace InkFlow.Core;

public enum PressureCurveKind : byte { Linear = 0, Gamma = 1 }

/// <summary>User-adjustable pressure response settings.</summary>
public sealed class InputSettings
{
    public bool PressureEnabled { get; set; } = true;
    public PressureCurveKind Curve { get; set; } = PressureCurveKind.Gamma;
    public double Gamma { get; set; } = 1.0;           // >1 = lighter press needed
    public double MinPressure { get; set; } = 0.0;     // floor (mouse safety)
    public double MaxPressure { get; set; } = 1.0;     // ceiling
    /// <summary>0 = raw pen (jittery), 1 = maximum smoothing (laggy). Recommended 0.45.</summary>
    public double StabilizerStrength { get; set; } = 0.45;
    public bool PalmRejection { get; set; } = true;
}

/// <summary>Maps raw normalized pressure (0..1) through the user curve.</summary>
public static class PressureCurve
{
    public static double Apply(double raw, InputSettings s)
    {
        double p = Math.Clamp(raw, 0.0, 1.0);
        if (!s.PressureEnabled) return 1.0;
        if (s.Curve == PressureCurveKind.Gamma && s.Gamma != 1.0)
            p = Math.Pow(p, s.Gamma);
        p = s.MinPressure + p * (s.MaxPressure - s.MinPressure);
        return Math.Clamp(p, 0.0, 1.0);
    }
}
