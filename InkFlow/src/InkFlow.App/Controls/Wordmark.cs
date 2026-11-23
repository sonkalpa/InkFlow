using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace InkFlow.App.Controls;

/// <summary>
/// The Inkflow wordmark. WPF's TextBlock has no letter-spacing property, so
/// this small control lays out each glyph with an exact tracking value. The
/// type is set in a restrained display sans with a semi-bold weight — quiet,
/// confident and independent of the brand mark.
/// </summary>
public sealed class Wordmark : FrameworkElement
{
    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(
        nameof(Text), typeof(string), typeof(Wordmark),
        new FrameworkPropertyMetadata("InkFlow",
            FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty TrackingProperty = DependencyProperty.Register(
        nameof(Tracking), typeof(double), typeof(Wordmark),
        new FrameworkPropertyMetadata(0.7,
            FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty FontFamilyProperty = DependencyProperty.Register(
        nameof(FontFamily), typeof(FontFamily), typeof(Wordmark),
        new FrameworkPropertyMetadata(new FontFamily("Aptos Display, Segoe UI Variable Display, Segoe UI"),
            FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty FontSizeProperty = DependencyProperty.Register(
        nameof(FontSize), typeof(double), typeof(Wordmark),
        new FrameworkPropertyMetadata(21.0,
            FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty FontWeightProperty = DependencyProperty.Register(
        nameof(FontWeight), typeof(FontWeight), typeof(Wordmark),
        new FrameworkPropertyMetadata(FontWeights.SemiBold,
            FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ForegroundProperty = DependencyProperty.Register(
        nameof(Foreground), typeof(Brush), typeof(Wordmark),
        new FrameworkPropertyMetadata(Brushes.Black, FrameworkPropertyMetadataOptions.AffectsRender));

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public double Tracking
    {
        get => (double)GetValue(TrackingProperty);
        set => SetValue(TrackingProperty, value);
    }

    public FontFamily FontFamily
    {
        get => (FontFamily)GetValue(FontFamilyProperty);
        set => SetValue(FontFamilyProperty, value);
    }

    public double FontSize
    {
        get => (double)GetValue(FontSizeProperty);
        set => SetValue(FontSizeProperty, value);
    }

    public FontWeight FontWeight
    {
        get => (FontWeight)GetValue(FontWeightProperty);
        set => SetValue(FontWeightProperty, value);
    }

    public Brush Foreground
    {
        get => (Brush)GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var (width, height) = MeasureGlyphs();
        return new Size(width, height);
    }

    protected override void OnRender(DrawingContext dc)
    {
        var typeface = new Typeface(FontFamily, FontStyles.Normal, FontWeight, FontStretches.Normal);
        double x = 0;
        foreach (char c in Text ?? "")
        {
            var glyph = new FormattedText(c.ToString(), CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight, typeface, FontSize, Foreground, 1.0);
            dc.DrawText(glyph, new Point(x, 0));
            x += glyph.Width + Tracking;
        }
    }

    private (double Width, double Height) MeasureGlyphs()
    {
        string text = Text ?? "";
        if (text.Length == 0) return (0, 0);

        var typeface = new Typeface(FontFamily, FontStyles.Normal, FontWeight, FontStretches.Normal);
        double width = 0, height = 0;
        foreach (char c in text)
        {
            var glyph = new FormattedText(c.ToString(), CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight, typeface, FontSize, Brushes.Black, 1.0);
            width += glyph.Width;
            height = Math.Max(height, glyph.Height);
        }
        return (width + Tracking * (text.Length - 1), height);
    }
}
