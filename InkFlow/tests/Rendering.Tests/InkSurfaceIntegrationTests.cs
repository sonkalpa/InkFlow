using InkFlow.Core;
using InkFlow.Input;
using InkFlow.Rendering;

namespace Rendering.Tests;

/// <summary>
/// Full-pipeline integration tests: simulate pen packets the way the app does
/// (OnDown → OnMove×N → OnUp) and verify ink is actually committed to the
/// page cache bitmap — the exact symptom reported as "line disappears on pen-up".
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

    private static InkSurface DrawSampleStroke(out Box strokeRegion)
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

        var st = surface.Strokes[0];
        strokeRegion = st.Bounds;
        return surface;
    }

    [Fact]
    public void Stroke_is_kept_in_vector_list_after_pen_up()
    {
        RunSTA(() =>
        {
            var surface = DrawSampleStroke(out _);
            Assert.Single(surface.Strokes);
            Assert.Equal(31, surface.Strokes[0].Points.Count);
        });
    }

    [Fact]
    public void Stroke_is_baked_into_page_cache_after_pen_up()
    {
        RunSTA(() =>
        {
            var surface = DrawSampleStroke(out var region);
            int inkPixels = surface.CountInkPixels(region);
            Assert.True(inkPixels > 50, $"expected ink baked into cache, found {inkPixels} ink pixels in {region.Width}x{region.Height}");
        });
    }

    [Fact]
    public void Undo_removes_baked_ink()
    {
        RunSTA(() =>
        {
            var surface = DrawSampleStroke(out var region);
            int before = surface.CountInkPixels(region);
            Assert.True(surface.Undo.Undo());
            int after = surface.CountInkPixels(region);
            Assert.True(before > 50);
            Assert.Equal(0, after);
        });
    }

    [Fact]
    public void Clear_page_empties_cache()
    {
        RunSTA(() =>
        {
            var surface = DrawSampleStroke(out var region);
            surface.ClearPage();
            Assert.Empty(surface.Strokes);
            Assert.Equal(0, surface.CountInkPixels(new Box(0, 0, 1200, 800)));
        });
    }

    [Fact]
    public void Load_strokes_rebakes_everything()
    {
        RunSTA(() =>
        {
            var surface = DrawSampleStroke(out var region);
            var data = surface.SerializeStrokes();

            var fresh = new InkSurface();
            fresh.LoadStrokes(data);
            Assert.Single(fresh.Strokes);
            Assert.True(fresh.CountInkPixels(region) > 50, "restored strokes must re-bake into the cache");
        });
    }
}
