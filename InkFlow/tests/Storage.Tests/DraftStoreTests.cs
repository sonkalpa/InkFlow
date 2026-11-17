using InkFlow.Core;
using InkFlow.Core.Serialization;
using InkFlow.Storage;

namespace Storage.Tests;

public class DraftStoreTests
{
    private static string TempPath()
    {
        string dir = Path.Combine(Path.GetTempPath(), "inkflow-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return Path.Combine(dir, "test.inkdraft");
    }

    private static Stroke MakeStroke(ulong id)
    {
        var s = new Stroke { Id = id, Color = new RgbaColor(1, 2, 3, 255), BaseWidth = 2, Opacity = 1 };
        s.Points.Add(new StrokePoint(1, 2, 0.5, 0));
        s.Points.Add(new StrokePoint(8, 9, 0.9, 10));
        s.RecomputeBounds(3);
        return s;
    }

    [Fact]
    public void Save_then_load_round_trips()
    {
        string path = TempPath();
        var strokes = new List<Stroke> { MakeStroke(1), MakeStroke(2) };
        DraftStore.Save(path, StrokeCodec.Encode(strokes));

        var loaded = DraftStore.TryLoadStrokes(path);
        Assert.NotNull(loaded);
        Assert.Equal(2, loaded!.Count);
        Assert.Equal(strokes[0].Color, loaded[0].Color);
        Assert.Equal(2, loaded[1].Points.Count);
    }

    [Fact]
    public void Missing_file_returns_null()
    {
        Assert.Null(DraftStore.TryLoadStrokes(TempPath()));
    }

    [Fact]
    public void Corrupt_file_returns_null_not_throws()
    {
        string path = TempPath();
        File.WriteAllBytes(path, new byte[] { 9, 9, 9 });
        Assert.Null(DraftStore.TryLoadStrokes(path));
    }

    [Fact]
    public void Save_is_atomic_no_tmp_left_behind()
    {
        string path = TempPath();
        DraftStore.Save(path, StrokeCodec.Encode(new[] { MakeStroke(1) }));
        Assert.True(File.Exists(path));
        Assert.False(File.Exists(path + ".tmp"));
    }
}
