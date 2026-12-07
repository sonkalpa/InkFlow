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
        ["BgBrush"] = Hex("#F5F5F7"),
        ["SurfaceBrush"] = Hex("#FFFFFF"),
        ["SurfaceAltBrush"] = Hex("#F5F5F7"),
        ["SidebarBrush"] = Hex("#FBFBFD"),
        ["BorderBrush"] = Hex("#D2D2D7"),
        ["TextBrush"] = Hex("#1D1D1F"),
        ["TextMutedBrush"] = Hex("#6E6E73"),
        ["AccentBrush"] = Hex("#0066CC"),
        ["AccentHoverBrush"] = Hex("#0071E3"),
        ["AccentSoftBrush"] = Hex("#E5F0FB"),
        ["DangerBrush"] = Hex("#FF3B30"),
        ["DangerSoftBrush"] = Hex("#FDECEB"),
        ["ChromeBg"] = Hex("#F5F5F7"),
        ["ToolbarBg"] = Hex("#FFFFFF"),
        ["Accent"] = Hex("#0066CC"),
        ["TextFg"] = Hex("#1D1D1F"),
        ["TextDim"] = Hex("#6E6E73"),
    };

    private static readonly Dictionary<string, Color> DarkPalette = new()
    {
        ["BgBrush"] = Hex("#000000"),
        ["SurfaceBrush"] = Hex("#1C1C1E"),
        ["SurfaceAltBrush"] = Hex("#2C2C2E"),
        ["SidebarBrush"] = Hex("#111113"),
        ["BorderBrush"] = Hex("#38383A"),
        ["TextBrush"] = Hex("#F5F5F7"),
        ["TextMutedBrush"] = Hex("#98989D"),
        ["AccentBrush"] = Hex("#2997FF"),
        ["AccentHoverBrush"] = Hex("#4DA8FF"),
        ["AccentSoftBrush"] = Hex("#0D2A47"),
        ["DangerBrush"] = Hex("#FF453A"),
        ["DangerSoftBrush"] = Hex("#3A1B1A"),
        ["ChromeBg"] = Hex("#000000"),
        ["ToolbarBg"] = Hex("#1C1C1E"),
        ["Accent"] = Hex("#2997FF"),
        ["TextFg"] = Hex("#F5F5F7"),
        ["TextDim"] = Hex("#98989D"),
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
