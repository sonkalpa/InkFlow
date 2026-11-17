using InkFlow.Core;
using InkFlow.Rendering;

namespace Rendering.Tests;

public class BlendHelperTests
{
    private static byte[] Px(byte r, byte g, byte b, byte a) => new byte[] { r, g, b, a };

    [Fact]
    public void Opaque_source_replaces_destination()
    {
        byte[] dst = Px(10, 20, 30, 40);
        BlendHelper.BlendOver(dst, Px(200, 100, 50, 255));
        Assert.Equal((200, 100, 50, 255), (dst[0], dst[1], dst[2], dst[3]));
    }

    [Fact]
    public void Transparent_source_leaves_destination()
    {
        byte[] dst = Px(10, 20, 30, 40);
        BlendHelper.BlendOver(dst, Px(200, 100, 50, 0));
        Assert.Equal((10, 20, 30, 40), (dst[0], dst[1], dst[2], dst[3]));
    }

    [Fact]
    public void Half_alpha_blends()
    {
        byte[] dst = Px(0, 0, 0, 0);
        // src must be premultiplied Pbgra32: half-alpha white = 128,128,128,128
        BlendHelper.BlendOver(dst, Px(128, 128, 128, 128));
        Assert.InRange(dst[0], 125, 130);
        Assert.InRange(dst[3], 125, 130);
    }

    [Fact]
    public void Eraser_reduces_alpha()
    {
        byte[] dst = Px(255, 255, 255, 255);
        BlendHelper.EraseInPlace(dst, 128);
        Assert.InRange(dst[3], 126, 128);
        Assert.InRange(dst[0], 126, 128);
    }

    [Fact]
    public void Eraser_zero_strength_is_noop()
    {
        byte[] dst = Px(10, 20, 30, 40);
        BlendHelper.EraseInPlace(dst, 0);
        Assert.Equal((10, 20, 30, 40), (dst[0], dst[1], dst[2], dst[3]));
    }
}
