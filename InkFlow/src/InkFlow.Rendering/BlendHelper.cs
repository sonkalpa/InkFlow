using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using InkFlow.Core;

namespace InkFlow.Rendering;

/// <summary>Per-pixel Pbgra32 "source-over" composition for the page cache.</summary>
public static class BlendHelper
{
    /// <summary>
    /// dst = src over dst (premultiplied alpha, 4 bytes/pixel). Arrays equal length.
    /// </summary>
    public static void BlendOver(byte[] dst, byte[] src)
    {
        for (int i = 0; i < dst.Length; i += 4)
        {
            int sa = src[i + 3];
            if (sa == 0) continue;
            if (sa == 255)
            {
                dst[i] = src[i];
                dst[i + 1] = src[i + 1];
                dst[i + 2] = src[i + 2];
                dst[i + 3] = 255;
                continue;
            }
            int inv = 255 - sa;
            dst[i] = (byte)((src[i] * 255 + dst[i] * inv) / 255);
            dst[i + 1] = (byte)((src[i + 1] * 255 + dst[i + 1] * inv) / 255);
            dst[i + 2] = (byte)((src[i + 2] * 255 + dst[i + 2] * inv) / 255);
            dst[i + 3] = (byte)((sa * 255 + dst[i + 3] * inv) / 255);
        }
    }

    /// <summary>dst = dst * (1 - strength) — used by the pixel eraser (alpha-aware).</summary>
    public static void EraseInPlace(byte[] dst, byte strength)
    {
        if (strength <= 0) return;
        int inv = 255 - strength;
        for (int i = 0; i < dst.Length; i += 4)
        {
            dst[i] = (byte)(dst[i] * inv / 255);
            dst[i + 1] = (byte)(dst[i + 1] * inv / 255);
            dst[i + 2] = (byte)(dst[i + 2] * inv / 255);
            dst[i + 3] = (byte)(dst[i + 3] * inv / 255);
        }
    }
}
