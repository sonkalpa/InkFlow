using InkFlow.Core;
using InkFlow.Core.Serialization;

namespace InkFlow.Documents.Serialization;

/// <summary>
/// Compact binary codec for a single page (document format v2, little-endian).
/// Layout: "INK2" magic, version, page metadata, then the raw v1 stroke payload
/// produced by <see cref="StrokeCodec"/> — the stroke format stays untouched.
/// Stored as a BLOB in the notebook database; corrupt data throws and is handled
/// by callers as data loss, never a crash.
/// </summary>
public static class PageCodec
{
    private const uint Magic = 0x324B4E49; // "INK2"
    private const int Version = 2;

    public static byte[] Encode(Page page)
    {
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        w.Write(Magic);
        w.Write(Version);

        w.Write((byte)page.Template);
        w.Write((float)page.Size.Width);
        w.Write((float)page.Size.Height);
        w.Write(page.Background.R); w.Write(page.Background.G);
        w.Write(page.Background.B); w.Write(page.Background.A);
        w.Write(page.Id.ToByteArray());
        w.Write(page.Title);
        w.Write(page.CreatedUtc.ToUnixTimeMilliseconds());
        w.Write(page.ModifiedUtc.ToUnixTimeMilliseconds());

        byte[] strokes = StrokeCodec.Encode(page.Strokes);
        w.Write(strokes.Length);
        w.Write(strokes);
        w.Flush();
        return ms.ToArray();
    }

    public static Page Decode(byte[] data)
    {
        using var ms = new MemoryStream(data);
        using var r = new BinaryReader(ms);
        if (r.ReadUInt32() != Magic) throw new InvalidDataException("Not an InkFlow page blob.");
        int version = r.ReadInt32();
        if (version != 2) throw new InvalidDataException($"Unsupported page format version {version}.");

        var page = new Page
        {
            Template = (PageTemplate)r.ReadByte(),
            Size = new PageSize(r.ReadSingle(), r.ReadSingle()),
            Background = new RgbaColor(r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadByte()),
            Id = new Guid(r.ReadBytes(16)),
            Title = r.ReadString(),
            CreatedUtc = DateTimeOffset.FromUnixTimeMilliseconds(r.ReadInt64()),
            ModifiedUtc = DateTimeOffset.FromUnixTimeMilliseconds(r.ReadInt64()),
        };

        int strokeLen = r.ReadInt32();
        byte[] strokeData = r.ReadBytes(strokeLen);
        if (strokeData.Length != strokeLen) throw new InvalidDataException("Truncated stroke payload.");
        page.Strokes = StrokeCodec.Decode(strokeData);
        return page;
    }
}
