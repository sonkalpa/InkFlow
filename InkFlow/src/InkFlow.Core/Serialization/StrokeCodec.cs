namespace InkFlow.Core.Serialization;

/// <summary>
/// Compact binary codec for stroke lists (format v1, little-endian).
/// ~9 bytes per point: x f32, y f32, pressure u8.
/// </summary>
public static class StrokeCodec
{
    private const uint Magic = 0x494E4B31; // "INK1"

    public static byte[] Encode(IEnumerable<Stroke> strokes)
    {
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        w.Write(Magic);
        w.Write((int)1); // version

        var list = strokes as IList<Stroke> ?? strokes.ToList();
        w.Write(list.Count);
        foreach (var s in list)
        {
            w.Write(s.Id);
            w.Write((byte)s.Brush);
            w.Write(s.Color.R); w.Write(s.Color.G); w.Write(s.Color.B); w.Write(s.Color.A);
            w.Write((float)s.BaseWidth);
            w.Write((float)s.Opacity);
            w.Write(s.Points.Count);
            foreach (var p in s.Points)
            {
                w.Write((float)p.X);
                w.Write((float)p.Y);
                w.Write((byte)(Math.Clamp(p.Pressure, 0, 1) * 255));
            }
        }
        w.Flush();
        return ms.ToArray();
    }

    public static List<Stroke> Decode(byte[] data)
    {
        try
        {
            return DecodeCore(data);
        }
        catch (EndOfStreamException ex)
        {
            throw new InvalidDataException("Truncated stroke stream.", ex);
        }
    }

    private static List<Stroke> DecodeCore(byte[] data)
    {
        using var ms = new MemoryStream(data);
        using var r = new BinaryReader(ms);
        if (r.ReadUInt32() != Magic) throw new InvalidDataException("Not an InkFlow stroke stream.");
        int version = r.ReadInt32();
        if (version != 1) throw new InvalidDataException($"Unsupported stroke format version {version}.");

        int strokeCount = r.ReadInt32();
        var strokes = new List<Stroke>(strokeCount);
        for (int i = 0; i < strokeCount; i++)
        {
            var s = new Stroke
            {
                Id = r.ReadUInt64(),
                Brush = (BrushKind)r.ReadByte(),
                Color = new RgbaColor(r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadByte()),
                BaseWidth = r.ReadSingle(),
                Opacity = r.ReadSingle(),
            };
            int n = r.ReadInt32();
            s.Points.EnsureCapacity(n);
            for (int p = 0; p < n; p++)
            {
                float x = r.ReadSingle(), y = r.ReadSingle();
                byte pr = r.ReadByte();
                s.Points.Add(new StrokePoint(x, y, pr / 255.0, 0));
            }
            s.RecomputeBounds(s.BaseWidth * 1.5 + 4);
            strokes.Add(s);
        }
        return strokes;
    }
}
