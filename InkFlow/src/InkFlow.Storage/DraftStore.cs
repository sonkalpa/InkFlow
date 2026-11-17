using InkFlow.Core;
using InkFlow.Core.Serialization;

namespace InkFlow.Storage;

/// <summary>
/// Crash-safe file drafts for Milestone 1. Writes atomically (temp + move)
/// so a crash mid-write cannot corrupt the last good draft.
/// SQLite-backed notebooks replace this in Milestone 2.
/// </summary>
public static class DraftStore
{
    public static string DefaultDraftPath() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                     "InkFlow", "drafts", "current.inkdraft");

    public static void Save(string path, byte[] strokeData)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string tmp = path + ".tmp";
        File.WriteAllBytes(tmp, strokeData);
        File.Move(tmp, path, overwrite: true);
    }

    public static byte[]? TryLoad(string path)
    {
        try
        {
            return File.Exists(path) ? File.ReadAllBytes(path) : null;
        }
        catch (IOException)
        {
            return null;
        }
    }

    /// <summary>Loads strokes through the codec; returns null when absent/corrupt.</summary>
    public static List<Stroke>? TryLoadStrokes(string path)
    {
        var data = TryLoad(path);
        if (data == null) return null;
        try { return StrokeCodec.Decode(data); }
        catch { return null; }   // corrupt drafts are data loss, never a crash
    }
}
