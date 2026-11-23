using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;

namespace InkFlow.App;

/// <summary>
/// Windows 11-style Snap Layouts flyout for the custom maximise caption button.
/// WPF's WindowChrome replaces the native caption hit-testing, so the system
/// never shows its own flyout on hover. We reproduce it here and apply the
/// layout through the Win32 API against the current monitor's work area.
/// </summary>
internal sealed class SnapLayoutFlyout
{
    private const double PanelWidth = 238;

    private readonly Window _window;
    private readonly Button _anchor;
    private readonly Popup _popup;
    private readonly DispatcherTimer _closeTimer;
    private object? _anchorTooltip;
    private bool _pointerOverPopup;

    public SnapLayoutFlyout(Window window, Button anchor)
    {
        _window = window;
        _anchor = anchor;

        _popup = new Popup
        {
            PlacementTarget = anchor,
            Placement = PlacementMode.Bottom,
            StaysOpen = true,
            AllowsTransparency = true,
            PopupAnimation = PopupAnimation.Fade,
            Child = BuildPanel(),
        };

        _popup.Closed += (_, _) => RestoreTooltip();

        _closeTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
        _closeTimer.Tick += (_, _) =>
        {
            // Opening the popup can make the anchor raise MouseLeave even though
            // the pointer never moved. Keep it open while the pointer is on
            // either surface; otherwise close.
            if (_anchor.IsMouseOver || _pointerOverPopup)
            {
                _closeTimer.Stop();
                return;
            }
            Hide();
        };

        _window.LocationChanged += (_, _) => Hide();
        _window.SizeChanged += (_, _) => Hide();
        _window.PreviewMouseDown += (_, _) => { if (_popup.IsOpen) Hide(); };
        _window.Deactivated += (_, _) => Hide();
    }

    public void Show()
    {
        _closeTimer.Stop();
        if (_popup.IsOpen) return;

        // The native tooltip would cover the flyout; restore it on close.
        _anchorTooltip = _anchor.ToolTip;
        _anchor.ToolTip = null;

        _popup.HorizontalOffset = -(PanelWidth - _anchor.ActualWidth);
        _popup.VerticalOffset = 2;
        _popup.IsOpen = true;
    }

    public void ScheduleHide()
    {
        _closeTimer.Stop();
        _closeTimer.Start();
    }

    public void Hide()
    {
        _closeTimer.Stop();
        _pointerOverPopup = false;
        if (_popup.IsOpen) _popup.IsOpen = false;
        RestoreTooltip();
    }

    private void RestoreTooltip()
    {
        if (_anchorTooltip is null) return;
        _anchor.ToolTip = _anchorTooltip;
        _anchorTooltip = null;
    }

    private FrameworkElement BuildPanel()
    {
        var panel = new Border
        {
            Width = PanelWidth,
            Background = Res("SurfaceBrush"),
            BorderBrush = Res("BorderBrush"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(8),
            Effect = (Effect)_window.FindResource("CardShadow"),
        };
        panel.MouseEnter += (_, _) => { _pointerOverPopup = true; _closeTimer.Stop(); };
        panel.MouseLeave += (_, _) => { _pointerOverPopup = false; ScheduleHide(); };

        var stack = new StackPanel();
        var quadrants = new Grid { Margin = new Thickness(0, 0, 0, 0), };
        quadrants.ColumnDefinitions.Add(new ColumnDefinition());
        quadrants.ColumnDefinitions.Add(new ColumnDefinition());
        quadrants.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(52) });
        quadrants.RowDefinitions.Add(new RowDefinition());
        quadrants.RowDefinitions.Add(new RowDefinition());

        AddAt(quadrants, 0, 0, LayoutButton("Top left", new[] { C(0, 0, .5, .5) }, () => Snap(0, 0, .5, .5)));
        AddAt(quadrants, 1, 0, LayoutButton("Top right", new[] { C(.5, 0, .5, .5) }, () => Snap(.5, 0, .5, .5)));
        AddAt(quadrants, 0, 1, LayoutButton("Bottom left", new[] { C(0, .5, .5, .5) }, () => Snap(0, .5, .5, .5)));
        AddAt(quadrants, 1, 1, LayoutButton("Bottom right", new[] { C(.5, .5, .5, .5) }, () => Snap(.5, .5, .5, .5)));

        var maxButton = LayoutButton("Maximize", new[] { C(0, 0, 1, 1) },
            () => SystemCommands.MaximizeWindow(_window));
        Grid.SetRow(maxButton, 0);
        Grid.SetColumn(maxButton, 2);
        Grid.SetRowSpan(maxButton, 2);
        quadrants.Children.Add(maxButton);
        stack.Children.Add(quadrants);

        stack.Children.Add(new Border
        {
            Height = 1,
            Background = Res("BorderBrush"),
            Margin = new Thickness(2, 8, 2, 8),
        });

        var halves = new Grid();
        halves.ColumnDefinitions.Add(new ColumnDefinition());
        halves.ColumnDefinitions.Add(new ColumnDefinition());
        halves.RowDefinitions.Add(new RowDefinition());
        halves.RowDefinitions.Add(new RowDefinition());

        AddAt(halves, 0, 0, LayoutButton("Snap left", new[] { C(0, 0, .5, 1) }, () => Snap(0, 0, .5, 1)));
        AddAt(halves, 1, 0, LayoutButton("Snap right", new[] { C(.5, 0, .5, 1) }, () => Snap(.5, 0, .5, 1)));
        AddAt(halves, 0, 1, LayoutButton("Snap top", new[] { C(0, 0, 1, .5) }, () => Snap(0, 0, 1, .5)));
        AddAt(halves, 1, 1, LayoutButton("Snap bottom", new[] { C(0, .5, 1, .5) }, () => Snap(0, .5, 1, .5)));
        stack.Children.Add(halves);

        panel.Child = stack;
        return panel;
    }

    private static void AddAt(Grid grid, int col, int row, UIElement child)
    {
        Grid.SetColumn(child, col);
        Grid.SetRow(child, row);
        grid.Children.Add(child);
    }

    private static (double X, double Y, double W, double H) C(double x, double y, double w, double h) => (x, y, w, h);

    private Button LayoutButton(string tooltip, (double X, double Y, double W, double H)[] cells, Action apply)
    {
        var button = new Button
        {
            Style = (Style)_window.FindResource("ToolButton"),
            Padding = new Thickness(4),
            Margin = new Thickness(2),
            ToolTip = tooltip,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Content = Preview(cells),
        };
        button.Click += (_, _) => { apply(); Hide(); };
        button.MouseEnter += (_, _) => _closeTimer.Stop();
        button.MouseLeave += (_, _) => ScheduleHide();
        return button;
    }

    private static FrameworkElement Preview((double X, double Y, double W, double H)[] cells)
    {
        const double pw = 42, ph = 28;
        var canvas = new Canvas
        {
            Width = pw,
            Height = ph,
            Background = new SolidColorBrush(Color.FromRgb(46, 48, 56)),
        };
        foreach (var (x, y, w, h) in cells)
        {
            var rect = new Border
            {
                Width = Math.Max(2, pw * w - 3),
                Height = Math.Max(2, ph * h - 3),
                CornerRadius = new CornerRadius(2),
                Background = Brushes.White,
            };
            Canvas.SetLeft(rect, pw * x + 1.5);
            Canvas.SetTop(rect, ph * y + 1.5);
            canvas.Children.Add(rect);
        }
        return canvas;
    }

    private Brush Res(string key) => (Brush)_window.FindResource(key);

    private void Snap(double x, double y, double w, double h)
    {
        RECT work = WorkArea();
        IntPtr hwnd = new WindowInteropHelper(_window).Handle;

        // A maximised window cannot be moved with SetWindowPos; restore first.
        ShowWindow(hwnd, SwRestore);

        double dip = VisualTreeHelper.GetDpi(_window).DpiScaleX;
        int border = (int)Math.Round(7 * dip);

        int workW = work.Right - work.Left;
        int workH = work.Bottom - work.Top;
        int px = work.Left + (int)Math.Round(x * workW);
        int py = work.Top + (int)Math.Round(y * workH);
        int pw = (int)Math.Round(w * workW);
        int ph = (int)Math.Round(h * workH);

        SetWindowPos(hwnd, IntPtr.Zero,
            px - border, py - border, pw + 2 * border, ph + 2 * border,
            SwpNoZOrder | SwpNoActivate);
    }

    private RECT WorkArea()
    {
        IntPtr hwnd = new WindowInteropHelper(_window).Handle;
        IntPtr monitor = MonitorFromWindow(hwnd, MonitorDefaultToNearest);
        var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        GetMonitorInfo(monitor, ref info);
        return info.rcWork;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MONITORINFO
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public int dwFlags;
    }

    private const uint MonitorDefaultToNearest = 2;
    private const int SwRestore = 9;
    private const uint SwpNoZOrder = 0x0004;
    private const uint SwpNoActivate = 0x0010;

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

    [DllImport("user32.dll")]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter,
        int x, int y, int cx, int cy, uint uFlags);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
}
