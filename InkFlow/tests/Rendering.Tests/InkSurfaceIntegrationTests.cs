using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using InkFlow.Core;
using InkFlow.Input;
using InkFlow.Rendering;

/// <summary>
/// Full-pipeline integration tests: simulate pen packets the way the app does
/// (OnDown → OnMove×N → OnUp) and verify ink is actually committed as a
/// retained stroke visual — the exact symptom reported as "line disappears on pen-up".
/// </summary>
public class InkSurfaceIntegrationTests
{
    private static void RunSTA(Action action)
    {
        Exception? error = null;
        var t = new Thread(() =>
        {
            try { action(); }
            catch (Exception ex) { error = ex; }
        });
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        t.Join(TimeSpan.FromSeconds(30));
        if (error != null) throw error;
    }

    private static InkSurface DrawSampleStroke()
    {
        var surface = new InkSurface();
        surface.SetBrush(new ActiveBrush
        {
            Kind = BrushKind.FineTip,
            Thickness = 4,
            Color = new RgbaColor(0, 0, 0, 255),
        });
        surface.SetTool(ToolMode.Draw);

        surface.OnDown(new InkPacket(50, 50, 0.8, PointerKind.Mouse, 0));
        for (int i = 1; i <= 30; i++)
            surface.OnMove(new InkPacket(50 + i * 5, 50 + i * 2, 0.8, PointerKind.Mouse, i * 1000));
        surface.OnUp(new InkPacket(200, 110, 0.8, PointerKind.Mouse, 31000));

        return surface;
    }

    [Fact]
    public void Stroke_is_kept_in_vector_list_after_pen_up()
    {
        RunSTA(() =>
        {
            var surface = DrawSampleStroke();
            Assert.Single(surface.Strokes);
            Assert.Equal(32, surface.Strokes[0].Points.Count); // 31 packets + exact pen-up point
        });
    }

    [Fact]
    public void Stroke_gets_a_retained_visual_after_pen_up()
    {
        RunSTA(() =>
        {
            var surface = DrawSampleStroke();
            Assert.Equal(1, surface.StrokeVisualCount);
        });
    }

    /// <summary>Pixel-level proof: rendering the surface must produce dark ink pixels.</summary>
    private static int CountDarkPixels(InkSurface surface)
    {
        var rtb = new RenderTargetBitmap(400, 300, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(surface);
        var px = new byte[400 * 300 * 4];
        rtb.CopyPixels(px, 400 * 4, 0);
        int dark = 0;
        for (int i = 0; i < px.Length; i += 4)
            if (px[i + 3] > 0 && px[i] < 128) dark++;
        return dark;
    }

    [Fact]
    public void Rendered_surface_shows_baked_ink_pixels()
    {
        RunSTA(() =>
        {
            var surface = DrawSampleStroke();
            int dark = CountDarkPixels(surface);
            Assert.True(dark > 100, $"expected visible ink, found {dark} dark pixels");
        });
    }

    [Fact]
    public void Undo_removes_the_visual()
    {
        RunSTA(() =>
        {
            var surface = DrawSampleStroke();
            Assert.True(surface.Undo.Undo());
            Assert.Empty(surface.Strokes);
            Assert.Equal(0, surface.StrokeVisualCount);
            Assert.Equal(0, CountDarkPixels(surface));
        });
    }

    [Fact]
    public void Clear_page_removes_everything()
    {
        RunSTA(() =>
        {
            var surface = DrawSampleStroke();
            surface.ClearPage();
            Assert.Empty(surface.Strokes);
            Assert.Equal(0, surface.StrokeVisualCount);
            Assert.Equal(0, CountDarkPixels(surface));
        });
    }

    [Fact]
    public void Load_strokes_rebuilds_visuals()
    {
        RunSTA(() =>
        {
            var surface = DrawSampleStroke();
            var data = surface.SerializeStrokes();

            var fresh = new InkSurface();
            fresh.LoadStrokes(data);
            Assert.Single(fresh.Strokes);
            Assert.Equal(1, fresh.StrokeVisualCount);
            Assert.True(CountDarkPixels(fresh) > 100, "restored strokes must render ink");
        });
    }

    [Fact]
    public void Pixel_eraser_splits_and_restores_on_undo()
    {
        RunSTA(() =>
        {
            var surface = DrawSampleStroke();
            surface.SetTool(ToolMode.ErasePixel);
            // erase a hole in the middle of the stroke (which runs (50,50)→(200,110))
            surface.OnDown(new InkPacket(125, 80, 1.0, PointerKind.Mouse, 100000));
            surface.OnMove(new InkPacket(126, 81, 1.0, PointerKind.Mouse, 101000));
            surface.OnUp(new InkPacket(127, 82, 1.0, PointerKind.Mouse, 102000));

            Assert.True(surface.Strokes.Count >= 2, "stroke should be split into pieces");
            Assert.True(surface.Undo.Undo());
            Assert.Single(surface.Strokes); // original restored
        });
    }
}
