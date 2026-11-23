using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace InkFlow.App.Controls;

/// <summary>
/// InkFlow's brand mark. A deep-charcoal tile holds a warm-cream editorial
/// capital I; a precise diagonal cut through the stem is the nib's ink slit.
/// Two flat colors, no gradient, no glow, no decoration — the geometry is all
/// the identity needs, so it stays strong from 16 px to 256 px.
///
/// The mark is also a Home button — clicking it returns to the library.
/// </summary>
public sealed class Logo : FrameworkElement
{
    private const double Design = 48;

    /// <summary>Raised when the mark is clicked (or activated with Enter/Space).</summary>
    public static readonly RoutedEvent ClickEvent = EventManager.RegisterRoutedEvent(
        nameof(Click), RoutingStrategy.Bubble, typeof(RoutedEventHandler), typeof(Logo));

    public event RoutedEventHandler Click
    {
        add => AddHandler(ClickEvent, value);
        remove => RemoveHandler(ClickEvent, value);
    }

    private bool _pressed;

    private static readonly SolidColorBrush TileBrush = Brush("#1C1B1A");
    private static readonly SolidColorBrush HoverTileBrush = Brush("#2A2927");
    private static readonly SolidColorBrush PressTileBrush = Brush("#111110");
    private static readonly SolidColorBrush MarkBrush = Brush("#F4EFE6");
    private static readonly Geometry TileShape = CreateTileShape();

    public Logo()
    {
        Width = Design;
        Height = Design;
        IsHitTestVisible = true;   // the mark is a Home button
        Focusable = true;
        Cursor = Cursors.Hand;
    }

    protected override Size MeasureOverride(Size availableSize) => new(
        double.IsNaN(Width) ? Design : Width,
        double.IsNaN(Height) ? Design : Height);

    protected override void OnMouseEnter(MouseEventArgs e)
    {
        base.OnMouseEnter(e);
        InvalidateVisual();
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        InvalidateVisual();
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        _pressed = true;
        CaptureMouse();
        Focus();
        InvalidateVisual();
        e.Handled = true;   // never let the caption start a window drag
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        bool activate = _pressed;
        _pressed = false;
        if (IsMouseCaptured) ReleaseMouseCapture();
        InvalidateVisual();
        e.Handled = true;
        if (activate) RaiseEvent(new RoutedEventArgs(ClickEvent, this));
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Key is not (Key.Enter or Key.Space)) return;
        _pressed = true;
        InvalidateVisual();
        e.Handled = true;
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        base.OnKeyUp(e);
        if (e.Key is not (Key.Enter or Key.Space) || !_pressed) return;
        _pressed = false;
        InvalidateVisual();
        RaiseEvent(new RoutedEventArgs(ClickEvent, this));
        e.Handled = true;
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = RenderSize.Width, h = RenderSize.Height;
        double size = Math.Min(w, h);
        if (size <= 0) return;

        double scale = size / Design;
        dc.PushTransform(new TranslateTransform((w - size) / 2, (h - size) / 2));
        dc.PushTransform(new ScaleTransform(scale, scale));

        dc.DrawGeometry(_pressed ? PressTileBrush : IsMouseOver ? HoverTileBrush : TileBrush, null, TileShape);

        // Editorial I: two asymmetric bars and a strong vertical stem.
        dc.DrawRectangle(MarkBrush, null, new Rect(11, 10, 26, 4.5));
        dc.DrawRectangle(MarkBrush, null, new Rect(20.75, 10, 6.5, 28));
        dc.DrawRectangle(MarkBrush, null, new Rect(9, 33.5, 30, 4.5));

        // The nib slit is negative space cut from the stem.
        dc.DrawGeometry(_pressed ? PressTileBrush : IsMouseOver ? HoverTileBrush : TileBrush, null, SlitShape);

        dc.Pop();
        dc.Pop();
    }

    private static readonly Geometry SlitShape = CreateSlitShape();

    static Logo()
    {
        TileShape.Freeze();
        SlitShape.Freeze();
    }

    private static SolidColorBrush Brush(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }

    private static Geometry CreateTileShape()
    {
        var geo = new StreamGeometry();
        using (var ctx = geo.Open())
        {
            const double r = 7;
            ctx.BeginFigure(new Point(r, 0), true, true);
            ctx.LineTo(new Point(Design - r, 0), true, false);
            ctx.ArcTo(new Point(Design, r), new Size(r, r), 0, false, SweepDirection.Clockwise, true, false);
            ctx.LineTo(new Point(Design, Design - r), true, false);
            ctx.ArcTo(new Point(Design - r, Design), new Size(r, r), 0, false, SweepDirection.Clockwise, true, false);
            ctx.LineTo(new Point(r, Design), true, false);
            ctx.ArcTo(new Point(0, Design - r), new Size(r, r), 0, false, SweepDirection.Clockwise, true, false);
            ctx.LineTo(new Point(0, r), true, false);
            ctx.ArcTo(new Point(r, 0), new Size(r, r), 0, false, SweepDirection.Clockwise, true, false);
        }
        return geo;
    }

    private static Geometry CreateSlitShape()
    {
        var geo = new StreamGeometry();
        using (var ctx = geo.Open())
        {
            ctx.BeginFigure(new Point(20.75, 25), true, true);
            ctx.LineTo(new Point(27.25, 18.5), true, false);
            ctx.LineTo(new Point(27.25, 21.5), true, false);
            ctx.LineTo(new Point(20.75, 28), true, false);
        }
        return geo;
    }
}
