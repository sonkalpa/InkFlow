using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;

namespace InkFlow.App.Controls;

/// <summary>
/// Monochrome vector icon rendered from a 24×24 path (Lucide geometry).
///
/// Why this exists: the previous UI used Segoe MDL2 private-use glyphs as button
/// content. WPF's ContentPresenter creates a TextBlock for string content, and this
/// app's implicit TextBlock style set FontFamily — which beats inheritance — so the
/// icon font was never applied and every glyph fell back to a box. Drawing geometry
/// directly cannot depend on a font being installed or on style inheritance.
///
/// The stroke brush is the inherited <see cref="TextElement.Foreground"/>, so an icon
/// automatically follows its button's foreground (accent when active, white on
/// primary buttons, muted when disabled via the button's opacity).
/// </summary>
public sealed class Icon : FrameworkElement
{
    public static readonly DependencyProperty DataProperty = DependencyProperty.Register(
        nameof(Data), typeof(Geometry), typeof(Icon),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty FillProperty = DependencyProperty.Register(
        nameof(Fill), typeof(Brush), typeof(Icon),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty StrokeThicknessProperty = DependencyProperty.Register(
        nameof(StrokeThickness), typeof(double), typeof(Icon),
        new FrameworkPropertyMetadata(1.8, FrameworkPropertyMetadataOptions.AffectsRender));

    public Geometry? Data
    {
        get => (Geometry?)GetValue(DataProperty);
        set => SetValue(DataProperty, value);
    }

    public Brush? Fill
    {
        get => (Brush?)GetValue(FillProperty);
        set => SetValue(FillProperty, value);
    }

    public double StrokeThickness
    {
        get => (double)GetValue(StrokeThicknessProperty);
        set => SetValue(StrokeThicknessProperty, value);
    }

    public Icon()
    {
        Width = 18;
        Height = 18;
        IsHitTestVisible = false;   // clicks belong to the owning button
        Focusable = false;
    }

    protected override void OnRender(DrawingContext dc)
    {
        Geometry? geometry = Data;
        if (geometry is null) return;

        double w = RenderSize.Width, h = RenderSize.Height;
        double size = Math.Min(w, h);
        if (size <= 0) return;

        double scale = size / 24.0;
        // Optical stroke clamping keeps tiny (11 px) icons crisp and large (46 px)
        // empty-state icons delicate instead of overly chunky.
        double screenStroke = Math.Clamp(StrokeThickness * scale, 1.15, 2.0);
        Brush stroke = TextElement.GetForeground(this) ?? Brushes.Black;
        var pen = new Pen(stroke, screenStroke / scale)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
            LineJoin = PenLineJoin.Round,
        };

        dc.PushTransform(new TranslateTransform((w - size) / 2, (h - size) / 2));
        dc.PushTransform(new ScaleTransform(scale, scale));
        dc.DrawGeometry(Fill, pen, geometry);
        dc.Pop();
        dc.Pop();
    }

    protected override Size MeasureOverride(Size availableSize) => new(
        double.IsNaN(Width) ? 18 : Width,
        double.IsNaN(Height) ? 18 : Height);
}
