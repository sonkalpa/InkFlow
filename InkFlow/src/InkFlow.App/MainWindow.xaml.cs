using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using InkFlow.Core;
using InkFlow.Input;
using InkFlow.Rendering;
using InkFlow.Storage;
using Microsoft.Win32;

namespace InkFlow.App;

public partial class MainWindow : Window
{
    private readonly InputSettings _settings = new();
    private readonly StylusInputSource _input;
    private readonly DiagnosticsCollector _diag = new();
    private readonly DispatcherTimer _statusTimer = new();
    private readonly List<ActiveBrush> _brushes;
    private int _brushIndex;
    private bool _dirty;

    public MainWindow()
    {
        InitializeComponent();

        // Pen taps on toolbar controls must feel instant: disable press-and-hold,
        // flicks, and tap/touch feedback (these add latency to Click events).
        Stylus.SetIsPressAndHoldEnabled(this, false);
        Stylus.SetIsFlicksEnabled(this, false);
        Stylus.SetIsTapFeedbackEnabled(this, false);
        Stylus.SetIsTouchFeedbackEnabled(this, false);

        _brushes = BrushCatalog.Defaults().ToList();
        _brush.Kind = _brushes[0].Kind; _brush.Color = _brushes[0].Color; _brush.Thickness = _brushes[0].Thickness; _brush.Opacity = _brushes[0].Opacity;
        Surface.SetBrush(_brush);
        Surface.SetSettings(_settings);

        _input = new StylusInputSource(Surface, _settings);
        _input.Down += Surface.OnDown;
        _input.Move += Surface.OnMove;
        _input.Up += Surface.OnUp;

        // Content changes (stroke added, erase, undo/redo, clear) trigger instant save.
        Surface.Undo.Changed += OnContentChanged;

        // Diagnostics taps: subscribed after the surface handlers so they never run first.
        _input.Down += p => _diag.HandlePacket(p);
        _input.Move += p => _diag.HandlePacket(p);
        _input.Up += p => _diag.HandlePacket(p);

        Surface.Undo.Changed += OnContentChanged;

        // Instant persistence: any content change saves within 300 ms.
        _saveDebounce.Interval = TimeSpan.FromMilliseconds(300);
        _saveDebounce.Tick += (_, _) => { _saveDebounce.Stop(); Autosave(); };

        _statusTimer.Interval = TimeSpan.FromMilliseconds(250);
        _statusTimer.Tick += (_, _) => RefreshStatus();
        _statusTimer.Start();

        AutoRestoreDraft();
        UpdateStatus();
    }

    private readonly DispatcherTimer _saveDebounce = new();

    private void OnContentChanged()
    {
        _dirty = true;
        UpdateStatus();
        _saveDebounce.Stop();
        _saveDebounce.Start();
    }

    private ActiveBrush _brush = new();

    // ---------------- toolbar ----------------

    private void SetTool(ToolMode tool)
    {
        Surface.SetTool(tool);
        BtnPen.Style = tool == ToolMode.Draw
            ? (Style)FindResource("ActiveToolButton") : (Style)FindResource("ToolButton");
        BtnEraser.Style = tool == ToolMode.Draw
            ? (Style)FindResource("ToolButton") : (Style)FindResource("ActiveToolButton");
        StatusTool.Text = "tool: " + tool switch
        {
            ToolMode.Draw => _brush.Kind.ToString().ToLowerInvariant(),
            ToolMode.EraseStroke => "eraser (stroke)",
            _ => "eraser (pixel)",
        };
    }

    private void Pen_Click(object sender, RoutedEventArgs e) => SetTool(ToolMode.Draw);
    private void Eraser_Click(object sender, RoutedEventArgs e)
    {
        var next = Surface.Tool == ToolMode.EraseStroke ? ToolMode.ErasePixel
                 : Surface.Tool == ToolMode.ErasePixel ? ToolMode.Draw
                 : ToolMode.EraseStroke;
        SetTool(next);
    }

    private Popup? _colorPopup;

    private static readonly RgbaColor[] Palette =
    {
        new(25, 25, 30, 255),    // ink black
        new(20, 60, 160, 255),   // blue
        new(180, 30, 40, 255),   // red
        new(20, 120, 60, 255),   // green
        new(230, 140, 20, 255),  // orange
        new(140, 60, 180, 255),  // purple
        new(0, 0, 0, 0),         // (highlighter yellow handled by brush)
    };

    private void Color_Click(object sender, RoutedEventArgs e)
    {
        if (_colorPopup == null) BuildColorPopup();
        _colorPopup!.IsOpen = true;
    }

    private void BuildColorPopup()
    {
        var panel = new WrapPanel { Width = 150, Margin = new Thickness(10) };
        foreach (var c in Palette.Take(6))
        {
            var swatch = new Border
            {
                Width = 34, Height = 34,
                CornerRadius = new CornerRadius(17),
                Margin = new Thickness(4),
                Cursor = Cursors.Hand,
                Background = new SolidColorBrush(Color.FromArgb(c.A, c.R, c.G, c.B)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(255, 255, 255)),
                BorderThickness = new Thickness(1),
                ToolTip = "Use this color",
            };
            var color = c; // capture
            swatch.MouseLeftButtonUp += (_, _) =>
            {
                _brush.Color = color;
                Surface.SetBrush(_brush);
                UpdateColorSwatch();
                _colorPopup!.IsOpen = false;
                _dirty = true;
            };
            panel.Children.Add(swatch);
        }

        _colorPopup = new Popup
        {
            PlacementTarget = BtnColor,
            Placement = PlacementMode.Bottom,
            StaysOpen = false,
            AllowsTransparency = true,
            Child = new Border
            {
                Background = (Brush)FindResource("ToolbarBg"),
                CornerRadius = new CornerRadius(10),
                BorderBrush = (Brush)FindResource("Accent"),
                BorderThickness = new Thickness(1),
                Child = panel,
            },
        };
        UpdateColorSwatch();
    }

    private void UpdateColorSwatch()
    {
        var c = _brush.Color;
        ColorSwatch.Background = new SolidColorBrush(Color.FromArgb(c.A, c.R, c.G, c.B));
    }

    private void Brush_Click(object sender, RoutedEventArgs e)
    {
        _brushIndex = (_brushIndex + 1) % _brushes.Count;
        var b = _brushes[_brushIndex];
        _brush.Kind = b.Kind; _brush.Color = b.Color; _brush.Thickness = b.Thickness; _brush.Opacity = b.Opacity;
        SizeSlider.Value = b.Thickness;
        Surface.SetBrush(_brush);
        UpdateColorSwatch();
        BtnBrush.Content = b.Kind switch
        {
            BrushKind.FineTip => "Fine tip",
            BrushKind.Ballpoint => "Ballpoint",
            BrushKind.Fountain => "Fountain",
            BrushKind.Pencil => "Pencil",
            BrushKind.Highlighter => "Highlighter",
            _ => b.Kind.ToString(),
        };
        SetTool(ToolMode.Draw);
    }

    private void SizeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!IsLoaded) return;
        _brush.Thickness = SizeSlider.Value;
        Surface.SetBrush(_brush);
    }

    private void Undo_Click(object sender, RoutedEventArgs e) { if (Surface.Undo.Undo()) _dirty = true; }
    private void Redo_Click(object sender, RoutedEventArgs e) { if (Surface.Undo.Redo()) _dirty = true; }

    private void Clear_Click(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show(this, "Clear this page?", "InkFlow",
                MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
        {
            Surface.ClearPage();
            _dirty = true;
        }
    }

    // ---------------- keyboard ----------------

    private void Window_KeyDown(object sender, KeyEventArgs e)
    {
        bool ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
        if (ctrl && e.Key == Key.Z) { Undo_Click(sender, e); e.Handled = true; }
        else if (ctrl && e.Key == Key.Y) { Redo_Click(sender, e); e.Handled = true; }
        else if (e.Key == Key.P) SetTool(ToolMode.Draw);
        else if (e.Key == Key.E) Eraser_Click(sender, e);
        else if (ctrl && e.Key == Key.S) { SavePng(); e.Handled = true; }
        else if (e.Key == Key.Escape) Close();
    }

    private void SavePng()
    {
        var dlg = new SaveFileDialog { Filter = "PNG image|*.png", FileName = "inkflow-page.png" };
        if (dlg.ShowDialog(this) != true) return;
        ExportPng(dlg.FileName);
        _dirty = false;
    }

    private void ExportPng(string path)
    {
        int w = (int)Math.Ceiling(Surface.ActualWidth * (VisualTreeHelper.GetDpi(Surface).PixelsPerDip));
        int h = (int)Math.Ceiling(Surface.ActualHeight * (VisualTreeHelper.GetDpi(Surface).PixelsPerDip));
        var rtb = new RenderTargetBitmap(w, h, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
        rtb.Render(Surface);
        var enc = new System.Windows.Media.Imaging.PngBitmapEncoder();
        enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
        using var fs = File.Create(path);
        enc.Save(fs);
    }

    // ---------------- autosave / recovery ----------------

    private void Autosave(bool force = false)
    {
        if (!_dirty && !force) return;
        try
        {
            DraftStore.Save(DraftStore.DefaultDraftPath(), Surface.SerializeStrokes());
            _dirty = false;
        }
        catch (IOException) { /* next tick retries */ }
    }

    /// <summary>Silently restores the latest draft on launch — no prompt. Clear page for a fresh start.</summary>
    private void AutoRestoreDraft()
    {
        try
        {
            string path = DraftStore.DefaultDraftPath();
            if (!File.Exists(path)) return;
            var strokes = DraftStore.TryLoadStrokes(path);
            if (strokes == null || strokes.Count == 0) return;
            Surface.LoadStrokes(File.ReadAllBytes(path));
            StatusStrokes.Text = $"restored {strokes.Count} strokes";
        }
        catch (IOException) { }
    }

    // ---------------- status / chrome ----------------

    private void RefreshStatus()
    {
        StatusPressure.Text = _diag.PacketCount == 0 ? "pressure: —"
            : $"pressure: {_diag.LastPressure:P0}  ({_diag.LastSource})";
        StatusRate.Text = $"report rate: {( _diag.ReportHz > 0 ? $"{_diag.ReportHz:F0} Hz" : "—")}";
    }

    private void UpdateStatus()
    {
        StatusStrokes.Text = $"strokes: {Surface.Strokes.Count}";
    }

    private void TitleBar_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;
        // Don't drag when clicking the caption buttons (min/max/close).
        if (e.OriginalSource is DependencyObject src && FindAncestor<Button>(src) != null) return;
        DragMove();
    }

    private static T? FindAncestor<T>(DependencyObject? node) where T : DependencyObject
    {
        while (node != null && node is not T)
            node = System.Windows.Media.VisualTreeHelper.GetParent(node);
        return node as T;
    }

    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void Maximize_Click(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    private void Close_Click(object sender, RoutedEventArgs e) { Autosave(force: true); Close(); }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        Autosave(force: true);
        base.OnClosing(e);
    }
}
