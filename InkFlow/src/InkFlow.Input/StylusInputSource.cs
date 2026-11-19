using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using InkFlow.Core;

namespace InkFlow.Input;

/// <summary>
/// Bridges WPF's stylus/pointer events (WM_POINTER) to the engine.
/// Handles pressure extraction, palm rejection, and mouse fallback.
/// Coordinates are delivered in the attached element's DIU space.
/// </summary>
public sealed class StylusInputSource
{
    private readonly FrameworkElement _el;
    private readonly InputSettings _settings;
    private readonly Stopwatch _clock = Stopwatch.StartNew();

    private PointerKind _active;
    private bool _drawing;
    private bool _penInRange;
    private long _penLeftRangeUs;

    /// <summary>Fires once when a stroke starts (pen tip down / mouse down).</summary>
    public event Action<InkPacket>? Down;
    /// <summary>Fires for every packet while drawing.</summary>
    public event Action<InkPacket>? Move;
    /// <summary>Fires once when the stroke ends.</summary>
    public event Action<InkPacket>? Up;

    /// <summary>Fires whenever a pen comes into/out of range (hover) of the canvas.</summary>
    public event Action<bool>? PenRangeChanged;

    public StylusInputSource(FrameworkElement element, InputSettings settings)
    {
        _el = element;
        _settings = settings;

        _el.StylusDown += OnStylusDown;
        _el.StylusMove += OnStylusMove;
        _el.StylusUp += OnStylusUp;

        _el.StylusInRange += OnStylusInRange;
        _el.StylusOutOfRange += OnStylusOutOfRange;
        _el.StylusInAirMove += OnStylusInAirMove;

        _el.TouchDown += OnTouchDown;
        _el.TouchMove += OnTouchMove;
        _el.TouchUp += OnTouchUp;

        _el.MouseLeftButtonDown += OnMouseDown;
        _el.MouseMove += OnMouseMove;
        _el.MouseLeftButtonUp += OnMouseUp;

        // We own gestures ourselves; disable WPF's built-in touch behaviors.
        Stylus.SetIsFlicksEnabled(_el, false);
        Stylus.SetIsPressAndHoldEnabled(_el, false);
        _el.IsManipulationEnabled = false;
    }

    public long NowUs => _clock.ElapsedTicks * 1_000_000 / Stopwatch.Frequency;

    /// <summary>True while the pen hovers (or recently left) the canvas — touch/palm must be ignored.</summary>
    public bool PenSupersedesTouch =>
        _settings.PalmRejection && (_penInRange || NowUs - _penLeftRangeUs < 400_000);

    // ---- Pen ------------------------------------------------------------

    private void OnStylusDown(object sender, StylusDownEventArgs e)
    {
        _drawing = true;
        _active = PointerKind.Pen;
        _el.CaptureStylus();
        EmitStylusBatch(e, first: true);
        e.Handled = true;
    }

    private void OnStylusMove(object sender, StylusEventArgs e)
    {
        if (!_drawing || _active != PointerKind.Pen) return;
        EmitStylusBatch(e, first: false);
        e.Handled = true;
    }

    private void OnStylusUp(object sender, StylusEventArgs e)
    {
        if (_active == PointerKind.Pen)
        {
            EmitStylusBatch(e, first: false);
            var pos = e.GetPosition(_el);
            Up?.Invoke(new InkPacket(pos.X, pos.Y, GetPressure(e), PointerKind.Pen, NowUs));
            _drawing = false;
            _el.ReleaseStylusCapture();
            _active = PointerKind.Mouse;
        }
        e.Handled = true;
    }

    private void OnStylusInRange(object sender, StylusEventArgs e)
    {
        _penInRange = true;
        PenRangeChanged?.Invoke(true);
        e.Handled = true;
    }

    private void OnStylusOutOfRange(object sender, StylusEventArgs e)
    {
        _penInRange = false;
        _penLeftRangeUs = NowUs;
        PenRangeChanged?.Invoke(false);
        e.Handled = true;
    }

    private void OnStylusInAirMove(object sender, StylusEventArgs e)
    {
        // Hover: keep palm rejection hot while the pen hovers over the canvas.
        if (!_penInRange) { _penInRange = true; PenRangeChanged?.Invoke(true); }
        e.Handled = true;
    }

    private static double GetPressure(StylusEventArgs e)
    {
        var pts = e.GetStylusPoints(null);
        if (pts.Count == 0) return 1.0;
        var sp = pts[pts.Count - 1];
        try
        {
            if (sp.HasProperty(StylusPointProperties.NormalPressure))
                return sp.GetPropertyValue(StylusPointProperties.NormalPressure);
        }
        catch { /* property unavailable */ }
        return 1.0;
    }

    private void EmitStylusBatch(StylusEventArgs e, bool first)
    {
        StylusPointCollection pts = e.GetStylusPoints(_el);
        int n = pts.Count;
        for (int i = 0; i < n; i++)
        {
            var sp = pts[i];
            double pressure = 1.0;
            try
            {
                if (sp.HasProperty(StylusPointProperties.NormalPressure))
                    pressure = sp.GetPropertyValue(StylusPointProperties.NormalPressure);
            }
            catch { /* property unavailable */ }

            // StylusPoint X/Y are DIU in the element's coordinate space.
            var packet = new InkPacket(sp.X, sp.Y, pressure, PointerKind.Pen, NowUs);
            if (first && i == 0) Down?.Invoke(packet);
            else Move?.Invoke(packet);
        }
    }

    // ---- Touch (palm rejection & pan-only policy) -------------------------

    private void OnTouchDown(object? sender, TouchEventArgs e)
    {
        if (PenSupersedesTouch) { e.Handled = true; return; }
        // M1: touch behaves like a mouse-drawn stroke (fixed width).
        _drawing = true;
        _active = PointerKind.Touch;
        var p = e.GetTouchPoint(_el).Position;
        Down?.Invoke(new InkPacket(p.X, p.Y, 1.0, PointerKind.Touch, NowUs));
        e.Handled = true;
    }

    private void OnTouchMove(object? sender, TouchEventArgs e)
    {
        if (!_drawing || _active != PointerKind.Touch) { e.Handled = true; return; }
        var p = e.GetTouchPoint(_el).Position;
        Move?.Invoke(new InkPacket(p.X, p.Y, 1.0, PointerKind.Touch, NowUs));
        e.Handled = true;
    }

    private void OnTouchUp(object? sender, TouchEventArgs e)
    {
        if (_active == PointerKind.Touch)
        {
            var p = e.GetTouchPoint(_el).Position;
            Up?.Invoke(new InkPacket(p.X, p.Y, 1.0, PointerKind.Touch, NowUs));
            _drawing = false;
            _active = PointerKind.Mouse;
        }
        e.Handled = true;
    }

    // ---- Mouse fallback ---------------------------------------------------

    private void OnMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (_penInRange) return;                 // stray synthetic mouse events from a pen/touchscreen
        _drawing = true;
        _active = PointerKind.Mouse;
        _el.CaptureMouse();
        var p = e.GetPosition(_el);
        Down?.Invoke(new InkPacket(p.X, p.Y, 1.0, PointerKind.Mouse, NowUs));
        e.Handled = true;
    }

    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        if (!_drawing || _active != PointerKind.Mouse || e.LeftButton != MouseButtonState.Pressed) return;
        var p = e.GetPosition(_el);
        Move?.Invoke(new InkPacket(p.X, p.Y, 1.0, PointerKind.Mouse, NowUs));
        e.Handled = true;
    }

    private void OnMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (_active != PointerKind.Mouse) return;
        var p = e.GetPosition(_el);
        Up?.Invoke(new InkPacket(p.X, p.Y, 1.0, PointerKind.Mouse, NowUs));
        _drawing = false;
        _el.ReleaseMouseCapture();
        _active = PointerKind.Mouse;
        e.Handled = true;
    }
}
