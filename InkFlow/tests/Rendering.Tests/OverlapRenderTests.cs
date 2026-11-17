using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using InkFlow.Core;
using InkFlow.Input;
using InkFlow.Rendering;

/// <summary>
/// Reproduction tests for the "overlap erases ink" bug: a stroke that crosses
/// or retraces over itself (or over another stroke) must keep all its ink.
/// </summary>
public class OverlapRenderTests
{
    private static void RunSTA(Action action)
    {
        Exception? error = null;
        var t = new Thread(() => { try { action(); } catch (Exception ex) { error = ex; } });
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        t.Join(TimeSpan.FromSeconds(30));
        if (error != null) throw error;
    }

    private static InkSurface NewSurface()
    {
        var s = new InkSurface();
        s.SetBrush(new ActiveBrush { Kind = BrushKind.FineTip, Thickness = 6, Color = new RgbaColor(0, 0, 0, 255) });
        s.SetTool(ToolMode.Draw);
        return s;
    }

    private static void Draw(InkSurface s, params (double x, double y)[] pts)
    {
        s.OnDown(new InkPacket(pts[0].x, pts[0].y, 0.8, PointerKind.Mouse, 0));
        for (int i = 1; i < pts.Length; i++)
            s.OnMove(new InkPacket(pts[i].x, pts[i].y, 0.8, PointerKind.Mouse, i * 5000));
        var last = pts[^1];
        s.OnUp(new InkPacket(last.x, last.y, 0.8, PointerKind.Mouse, pts.Length * 5000L));
    }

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

    private static int DarkAt(InkSurface surface, double x, double y)
    {
        var rtb = new RenderTargetBitmap(400, 300, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(surface);
        var px = new byte[400 * 300 * 4];
        rtb.CopyPixels(px, 400 * 4, 0);
        int xi = (int)x, yi = (int)y;
        for (int dy = -3; dy <= 3; dy++)
            for (int dx = -3; dx <= 3; dx++)
            {
                int idx = ((yi + dy) * 400 + (xi + dx)) * 4;
                if (px[idx + 3] > 0 && px[idx] < 128) return 1;
            }
        return 0;
    }

    [Fact]
    public void Stroke_retracing_over_itself_keeps_ink()
    {
        RunSTA(() =>
        {
            var s = NewSurface();
            // pen goes right, then comes back left over the same line (retrace)
            Draw(s, (50, 100), (100, 100), (150, 100), (200, 100), (150, 100), (100, 100), (60, 100));
            int dark = CountDarkPixels(s);
            Assert.True(dark > 300, $"retraced line nearly invisible: {dark} dark px");
            Assert.Equal(1, DarkAt(s, 175, 100)); // far end kept
            Assert.Equal(1, DarkAt(s, 75, 100));  // retraced-over region kept
        });
    }

    [Fact]
    public void Second_stroke_crossing_first_does_not_erase_first()
    {
        RunSTA(() =>
        {
            var s = NewSurface();
            Draw(s, (60, 150), (120, 150), (180, 150));            // horizontal stroke 1
            Draw(s, (120, 80), (120, 120), (120, 180), (120, 220)); // vertical crosses it
            // intersection point must have ink (either stroke suffices), and stroke 1's
            // non-crossing part must be intact
            Assert.Equal(1, DarkAt(s, 60, 150));
            Assert.Equal(1, DarkAt(s, 180, 150));
            Assert.Equal(1, DarkAt(s, 120, 150)); // the crossing itself
        });
    }

    [Fact]
    public void Self_crossing_loop_keeps_ink_at_crossing()
    {
        RunSTA(() =>
        {
            var s = NewSurface();
            // a loop that crosses itself (like a cursive 'a' or 'e')
            Draw(s, (100, 200), (100, 120), (180, 100), (200, 170), (110, 190), (90, 150));
            Assert.Equal(1, DarkAt(s, 100, 200));
            Assert.Equal(1, DarkAt(s, 200, 170));
        });
    }

    [Fact]
    public void Subpixel_packets_do_not_blank_live_ink_mid_stroke()
    {
        RunSTA(() =>
        {
            var s = NewSurface();
            s.OnDown(new InkPacket(100, 150, 0.8, PointerKind.Mouse, 0));
            s.OnMove(new InkPacket(160, 150, 0.8, PointerKind.Mouse, 5000)); // real movement → live ink drawn

            // sub-pixel packets (the 2000 Hz case): live ink must stay visible
            s.OnMove(new InkPacket(160.2, 150.1, 0.8, PointerKind.Mouse, 6000));
            s.OnMove(new InkPacket(160.4, 150.2, 0.8, PointerKind.Mouse, 7000));
            Assert.Equal(1, DarkAt(s, 130, 150)); // live stroke still on screen

            s.OnUp(new InkPacket(160.4, 150.2, 0.8, PointerKind.Mouse, 8000));
            Assert.Equal(1, DarkAt(s, 130, 150)); // committed ink too
        });
    }
}
