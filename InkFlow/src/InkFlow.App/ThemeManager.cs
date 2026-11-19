using System.IO;
using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

namespace InkFlow.App;

/// <summary>
/// Live theme switching. The palette brushes are resources shared by every control
/// (via StaticResource), so updating the <see cref="SolidColorBrush.Color"/> in place
/// repaints the whole application instantly — no restart, no re-navigation, no lost
/// state. "System" follows the Windows app-theme setting.
/// </summary>
public static class ThemeManager
{
    public static bool IsDark { get; private set; }

    private static readonly Dictionary<string, Color> LightPalette = new()
    {
        ["BgBrush"] = Hex("#F7F8FC"),
        ["SurfaceBrush"] = Hex("#FFFFFF"),
        ["SurfaceAltBrush"] = Hex("#F1F3F8"),
        ["SidebarBrush"] = Hex("#FDFDFE"),
        ["BorderBrush"] = Hex("#E3E6EE"),
        ["TextBrush"] = Hex("#1B1F2A"),
        ["TextMutedBrush"] = Hex("#6B7280"),
        ["AccentBrush"] = Hex("#4F7CFF"),
        ["AccentHoverBrush"] = Hex("#3B66E8"),
        ["AccentSoftBrush"] = Hex("#E8EEFF"),
        ["DangerBrush"] = Hex("#E5484D"),
        ["DangerSoftBrush"] = Hex("#FDEBEC"),
        ["ChromeBg"] = Hex("#F7F8FC"),
        ["ToolbarBg"] = Hex("#FFFFFF"),
        ["Accent"] = Hex("#4F7CFF"),
        ["TextFg"] = Hex("#1B1F2A"),
        ["TextDim"] = Hex("#6B7280"),
    };

    private static readonly Dictionary<string, Color> DarkPalette = new()
    {
        ["BgBrush"] = Hex("#101218"),
        ["SurfaceBrush"] = Hex("#191C24"),
        ["SurfaceAltBrush"] = Hex("#232733"),
        ["SidebarBrush"] = Hex("#151821"),
        ["BorderBrush"] = Hex("#2B3040"),
        ["TextBrush"] = Hex("#ECEFF7"),
        ["TextMutedBrush"] = Hex("#9AA3B6"),
        ["AccentBrush"] = Hex("#7C9CFF"),
        ["AccentHoverBrush"] = Hex("#95B0FF"),
        ["AccentSoftBrush"] = Hex("#232F52"),
        ["DangerBrush"] = Hex("#FF6B72"),
        ["DangerSoftBrush"] = Hex("#3A2026"),
        ["ChromeBg"] = Hex("#101218"),
        ["ToolbarBg"] = Hex("#191C24"),
        ["Accent"] = Hex("#7C9CFF"),
        ["TextFg"] = Hex("#ECEFF7"),
        ["TextDim"] = Hex("#9AA3B6"),
    };

    /// <summary>Applies Light/Dark/System. Unknown values fall back to System.</summary>
    public static void Apply(string theme)
    {
        bool dark = theme switch
        {
            "Dark" => true,
            "Light" => false,
            _ => IsSystemDark(),
        };

        ResourceDictionary? resources = Application.Current?.Resources;
        if (resources is null) return;

        foreach (var (key, color) in dark ? DarkPalette : LightPalette)
        {
            if (resources[key] is SolidColorBrush brush && !brush.IsFrozen)
            {
                brush.Color = color;   // shared instance → every StaticResource user repaints
            }
            else
            {
                var replacement = new SolidColorBrush(color);
                replacement.Freeze();
                resources[key] = replacement;
            }
        }

        IsDark = dark;
        ThemeChanged?.Invoke();
    }

    /// <summary>Raised after a palette swap so the window can refresh derived visuals.</summary>
    public static event Action? ThemeChanged;

    /// <summary>Reads the Windows "app mode" preference; 0 means dark.</summary>
    public static bool IsSystemDark()
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme") is int value && value == 0;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static Color Hex(string value) => (Color)ColorConverter.ConvertFromString(value);
}
