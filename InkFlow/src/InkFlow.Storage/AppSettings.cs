using System.Text.Json;

namespace InkFlow.Storage;

/// <summary>
/// User preferences. Persisted as JSON next to the notebook database so a backup of
/// the data folder keeps behaviour and content together. Every property here is wired
/// to real app behaviour (see MainWindow); nothing is display-only.
/// </summary>
public sealed class AppSettings
{
    public string Theme { get; set; } = "System";              // Light | Dark | System
    public string DefaultTool { get; set; } = "FineTip";       // BrushKind name
    public string DefaultPenColor { get; set; } = "#FF1B1F2A";
    public double DefaultPenThickness { get; set; } = 3.0;
    public string DefaultHighlighterColor { get; set; } = "#FFFFD54F";
    public string DefaultPageTemplate { get; set; } = "Ruled"; // PageTemplate name
    public string DefaultPageSize { get; set; } = "Letter";    // Letter | A4
    public string DefaultNotebookFolder { get; set; } = "";
    public bool RestoreLastNotebook { get; set; }
    public string LastNotebookId { get; set; } = "";

    public bool PressureEnabled { get; set; } = true;
    public string PressureCurve { get; set; } = "Gamma";
    public double PressureGamma { get; set; } = 1.0;
    public double MinPressure { get; set; }
    public double MaxPressure { get; set; } = 1.0;
    public double StabilizerStrength { get; set; } = 0.45;
    public bool PalmRejection { get; set; } = true;

    public AppSettings Clone() => (AppSettings)MemberwiseClone();
}

/// <summary>Reads/writes <see cref="AppSettings"/> as JSON, tolerating missing or corrupt files.</summary>
public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
    };

    public SettingsStore(string? path = null) => FilePath = path ?? DefaultPath();

    public string FilePath { get; }

    public static string DefaultPath() => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "InkFlow", "settings.json");

    /// <summary>Loads settings; a missing, unreadable or malformed file yields defaults.</summary>
    public AppSettings Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return new AppSettings();
            string json = File.ReadAllText(FilePath);
            return JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? new AppSettings();
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            return new AppSettings();
        }
    }

    /// <summary>Writes atomically (temp file + replace) so a crash cannot truncate settings.</summary>
    public void Save(AppSettings settings)
    {
        string full = Path.GetFullPath(FilePath);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        string tmp = full + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(settings, JsonOptions));
        File.Move(tmp, full, overwrite: true);
    }
}
