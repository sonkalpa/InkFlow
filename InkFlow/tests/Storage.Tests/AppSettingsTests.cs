using InkFlow.Storage;

namespace Storage.Tests;

public class AppSettingsTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "inkflow-settings", Guid.NewGuid().ToString("N"));
    private string PathFile => Path.Combine(_dir, "settings.json");

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch (IOException) { }
    }

    [Fact]
    public void Load_MissingFile_ReturnsDefaults()
    {
        var store = new SettingsStore(PathFile);

        AppSettings s = store.Load();

        Assert.Equal("System", s.Theme);
        Assert.Equal("FineTip", s.DefaultTool);
        Assert.Equal("Ruled", s.DefaultPageTemplate);
        Assert.Equal("Letter", s.DefaultPageSize);
        Assert.False(s.RestoreLastNotebook);
    }

    [Fact]
    public void SaveThenLoad_RoundTripsEveryPreference()
    {
        var store = new SettingsStore(PathFile);
        var settings = new AppSettings
        {
            Theme = "Dark",
            DefaultTool = "Highlighter",
            DefaultPenColor = "#FF123456",
            DefaultPenThickness = 7.5,
            DefaultHighlighterColor = "#FF00FF00",
            DefaultPageTemplate = "DotGrid",
            DefaultPageSize = "A4",
            DefaultNotebookFolder = "School/Math",
            RestoreLastNotebook = true,
            LastNotebookId = Guid.NewGuid().ToString(),
        };

        store.Save(settings);
        AppSettings loaded = new SettingsStore(PathFile).Load();

        Assert.Equal("Dark", loaded.Theme);
        Assert.Equal("Highlighter", loaded.DefaultTool);
        Assert.Equal("#FF123456", loaded.DefaultPenColor);
        Assert.Equal(7.5, loaded.DefaultPenThickness);
        Assert.Equal("#FF00FF00", loaded.DefaultHighlighterColor);
        Assert.Equal("DotGrid", loaded.DefaultPageTemplate);
        Assert.Equal("A4", loaded.DefaultPageSize);
        Assert.Equal("School/Math", loaded.DefaultNotebookFolder);
        Assert.True(loaded.RestoreLastNotebook);
        Assert.Equal(settings.LastNotebookId, loaded.LastNotebookId);
    }

    [Fact]
    public void Load_CorruptFile_ReturnsDefaultsInsteadOfThrowing()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(PathFile, "{ not json ]");

        AppSettings s = new SettingsStore(PathFile).Load();

        Assert.Equal("System", s.Theme);
    }

    [Fact]
    public void Save_IsAtomic_AndLeavesNoTempFile()
    {
        var store = new SettingsStore(PathFile);
        store.Save(new AppSettings { Theme = "Light" });
        store.Save(new AppSettings { Theme = "Dark" });

        Assert.True(File.Exists(PathFile));
        Assert.False(File.Exists(PathFile + ".tmp"));
        Assert.Equal("Dark", store.Load().Theme);
    }
}
