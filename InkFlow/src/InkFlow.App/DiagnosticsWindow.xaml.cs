using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using InkFlow.Core;
using InkFlow.Input;

namespace InkFlow.App;

public partial class DiagnosticsWindow : Window
{
    private readonly InputSettings _settings;
    private readonly StylusInputSource _source;
    private readonly Action<bool> _penRangeHandler;

    public DiagnosticsWindow(StylusInputSource source, InputSettings settings)
    {
        InitializeComponent();
        _settings = settings;
        _source = source;

        DeviceList.ItemsSource = Tablet.TabletDevices
            .Cast<TabletDevice>()
            .Select(d => $"{d.Type}: {d.Name}")
            .ToList();

        PressureEnabled.IsChecked = settings.PressureEnabled;
        PalmRejection.IsChecked = settings.PalmRejection;
        CurveCombo.SelectedIndex = settings.Curve == PressureCurveKind.Gamma ? 1 : 0;
        GammaSlider.Value = settings.Gamma;
        MinPressure.Value = settings.MinPressure;
        MaxPressure.Value = settings.MaxPressure;
        Stabilizer.Value = settings.StabilizerStrength;

        _penRangeHandler = inRange =>
            Dispatcher.BeginInvoke(() =>
                Title = inRange ? "Tablet diagnostics — pen in range ✔" : "Tablet diagnostics");
        source.PenRangeChanged += _penRangeHandler;
    }

    private void Pressure_Changed(object sender, RoutedEventArgs e) => _settings.PressureEnabled = PressureEnabled.IsChecked == true;
    private void Palm_Changed(object sender, RoutedEventArgs e) => _settings.PalmRejection = PalmRejection.IsChecked == true;

    private void Curve_Changed(object sender, SelectionChangedEventArgs e) =>
        _settings.Curve = CurveCombo.SelectedIndex == 1 ? PressureCurveKind.Gamma : PressureCurveKind.Linear;

    private void Gamma_Changed(object sender, RoutedPropertyChangedEventArgs<double> e) => _settings.Gamma = e.NewValue;
    private void MinPressure_Changed(object sender, RoutedPropertyChangedEventArgs<double> e) =>
        _settings.MinPressure = Math.Min(e.NewValue, _settings.MaxPressure - 0.01);
    private void MaxPressure_Changed(object sender, RoutedPropertyChangedEventArgs<double> e) =>
        _settings.MaxPressure = Math.Max(e.NewValue, _settings.MinPressure + 0.01);
    private void Stabilizer_Changed(object sender, RoutedPropertyChangedEventArgs<double> e) =>
        _settings.StabilizerStrength = e.NewValue;

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        CompositionTarget.Rendering += OnFrame;
    }

    protected override void OnClosed(EventArgs e)
    {
        CompositionTarget.Rendering -= OnFrame;
        _source.PenRangeChanged -= _penRangeHandler;
        base.OnClosed(e);
    }

    private long _lastFrame;

    private void OnFrame(object? sender, EventArgs e)
    {
        // throttle to ~30 UI updates/sec
        long now = Environment.TickCount64;
        if (now - _lastFrame < 33) return;
        _lastFrame = now;

        PressureBar.Value = _settings.PressureEnabled
            ? PressureCurve.Apply(Collector?.LastPressure ?? 0, _settings)
            : 0;
        PressureValue.Text = _settings.PressureEnabled
            ? $"{PressureBar.Value:P0}" : "off";
        PacketCount.Text = $"packets: {Collector?.PacketCount ?? 0}";

        var hz = Collector?.ReportHz ?? 0;
        RateValue.Text = hz > 0 ? $"{hz:F0} Hz" : "—";

        DrawPressurePlot();
    }

    internal DiagnosticsCollector? Collector { get; set; }

    private void DrawPressurePlot()
    {
        if (Collector == null) return;
        var data = Collector.PressureSnapshot();
        if (data.Length == 0) return;

        double w = PressurePlot.ActualWidth, h = PressurePlot.ActualHeight;
        if (w <= 0 || h <= 0) return;

        // thin the history to at most plot-width samples
        const int MaxPts = 220;
        int stride = Math.Max(1, data.Length / MaxPts);

        var geo = new StreamGeometry();
        using (var g = geo.Open())
        {
            bool started = false;
            for (int i = 0; i < data.Length; i += stride)
            {
                double x = w * (i / (double)Math.Max(1, data.Length - 1));
                double y = h - data[i] * h;
                if (!started) { g.BeginFigure(new Point(x, y), false, false); started = true; }
                else g.LineTo(new Point(x, y), true, false);
            }
        }
        geo.Freeze();

        PressurePlot.Children.Clear();
        var path = new Path
        {
            Data = geo,
            Stroke = FindResource("Accent") as Brush ?? Brushes.CornflowerBlue,
            StrokeThickness = 1.5,
        };
        PressurePlot.Children.Add(path);
    }
}
