using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using InkFlow.Core;
using InkFlow.Core.Serialization;
using InkFlow.Documents;
using InkFlow.Documents.Serialization;
using InkFlow.Input;
using InkFlow.Rendering;
using InkFlow.Storage;
using Microsoft.Win32;
using DocPage = InkFlow.Documents.Page;

namespace InkFlow.App;

/// <summary>
/// The single application window. The sidebar is always the same object; the right-hand
/// pane swaps between the library, Settings and the ink workspace, so navigation never
/// rebuilds the window and never loses in-memory state. All library mutations go through
/// <see cref="NotebookStore"/> (SQLite) and all preferences through <see cref="SettingsStore"/>
/// (atomic JSON), which is what makes them survive a restart.
/// </summary>
public partial class MainWindow : Window
{
    // ── Engine ───────────────────────────────────────────────────────────────
    private readonly InputSettings _settings = new();
    private readonly StylusInputSource _input;
    private readonly DiagnosticsCollector _diag = new();
    private readonly DispatcherTimer _statusTimer = new();
    private readonly DispatcherTimer _saveDebounce = new();
    private readonly DispatcherTimer _themeWatch = new();
    private readonly List<ActiveBrush> _brushes;
    private ActiveBrush _brush = new();
    private int _brushIndex;
    private bool _dirty;
    private bool _loadingPage;
    private bool _startupComplete;
    private int _brandFlight;

    // ── Persistence ──────────────────────────────────────────────────────────
    private readonly NotebookStore _store;
    private readonly SettingsStore _settingsStore = new();
    private readonly AppSettings _appSettings;

    // ── Navigation / library state ───────────────────────────────────────────
    private Notebook? _notebook;
    private int _pageIndex;
    private string _libraryFilter = "All";
    private string _currentFolder = "";
    private bool _settingsVisible;
    private bool _loadingSettings;
    private bool _isFullScreen;
    private WindowState _preFullScreenState = WindowState.Normal;

    // ── UI-created objects kept alive ────────────────────────────────────────
    private Popup? _colorPopup;
    private SnapLayoutFlyout? _snapLayout;
    private DiagnosticsWindow? _diagnostics;
    private readonly List<(Button Button, string Hex)> _penSwatches = new();
    private readonly List<(Button Button, string Hex)> _highlighterSwatches = new();

    // ── Static option tables ─────────────────────────────────────────────────
    private sealed record Option<T>(string Name, T Value)
    {
        public override string ToString() => Name;
    }

    private static readonly List<Option<PageTemplate>> TemplateOptions = new()
    {
        new("Blank", PageTemplate.Blank),
        new("Ruled", PageTemplate.Ruled),
        new("College ruled", PageTemplate.CollegeRuled),
        new("Graph", PageTemplate.Graph),
        new("Dot grid", PageTemplate.DotGrid),
        new("Cornell", PageTemplate.Cornell),
        new("Music", PageTemplate.Music),
        new("Planner", PageTemplate.Planner),
    };

    private static readonly List<Option<BrushKind>> BrushOptions = new()
    {
        new("Fine tip", BrushKind.FineTip),
        new("Ballpoint", BrushKind.Ballpoint),
        new("Fountain", BrushKind.Fountain),
        new("Pencil", BrushKind.Pencil),
        new("Highlighter", BrushKind.Highlighter),
    };

    private static readonly List<Option<string>> SizeOptions = new()
    {
        new("US Letter (8.5 × 11 in)", "Letter"),
        new("A4 (210 × 297 mm)", "A4"),
    };

    private static readonly string[] PenPalette =
    {
        "#FF1B1F2A", // ink black
        "#FF1E50A0", // blue
        "#FFC0392B", // red
        "#FF1E7A46", // green
        "#FFB35C00", // orange
        "#FF6A3FD1", // purple
    };

    private static readonly string[] HighlighterPalette =
    {
        "#FFFFD54F", // yellow
        "#FF9BE36D", // green
        "#FF7FD1FF", // blue
        "#FFFF9BC7", // pink
        "#FFFFB26B", // orange
        "#FFD9C7FF", // lilac
    };

    private static readonly (string From, string To)[] CoverPalette =
    {
        ("#FF4F7CFF", "#FF7C4DFF"),
        ("#FF12B5A5", "#FF0E8F86"),
        ("#FFF2994A", "#FFEB5757"),
        ("#FF9B51E0", "#FF6A3FD1"),
        ("#FF2D9CDB", "#FF2F80ED"),
        ("#FF1B2A4A", "#FF2B3E6B"),
    };

    private const string TopLevelOption = "(Top level)";
    private const string NewFolderOption = "New folder…";

    // ═════════════════════════════════════════════════════════════════════════
    // Construction
    // ═════════════════════════════════════════════════════════════════════════

    public MainWindow()
    {
        InitializeComponent();

        _snapLayout = new SnapLayoutFlyout(this, MaximizeButton);

        Stylus.SetIsPressAndHoldEnabled(this, false);
        Stylus.SetIsFlicksEnabled(this, false);
        Stylus.SetIsTapFeedbackEnabled(this, false);
        Stylus.SetIsTouchFeedbackEnabled(this, false);

        // Preferences first: the theme must be right before the first paint.
        _appSettings = _settingsStore.Load();
        ThemeManager.Apply(_appSettings.Theme);
        ThemeManager.ThemeChanged += OnThemeChanged;

        _brushes = BrushCatalog.Defaults().ToList();
        ApplyEditorDefaults();

        _input = new StylusInputSource(Surface, _settings);
        _input.Down += Surface.OnDown;
        _input.Move += Surface.OnMove;
        _input.Up += Surface.OnUp;
        // Diagnostics taps are subscribed after the surface so they never run first.
        _input.Down += _diag.HandlePacket;
        _input.Move += _diag.HandlePacket;
        _input.Up += _diag.HandlePacket;

        // One subscription only: content changes schedule a save.
        Surface.Undo.Changed += OnContentChanged;

        _saveDebounce.Interval = TimeSpan.FromMilliseconds(300);
        _saveDebounce.Tick += (_, _) => { _saveDebounce.Stop(); FlushSave(); };

        _statusTimer.Interval = TimeSpan.FromMilliseconds(250);
        _statusTimer.Tick += (_, _) => RefreshStatus();
        _statusTimer.Start();

        // "System" follows Windows while the app runs, not just at launch.
        _themeWatch.Interval = TimeSpan.FromSeconds(10);
        _themeWatch.Tick += (_, _) =>
        {
            if (string.Equals(_appSettings.Theme, "System", StringComparison.OrdinalIgnoreCase) &&
                ThemeManager.IsSystemDark() != ThemeManager.IsDark)
            {
                ThemeManager.Apply("System");
            }
        };
        _themeWatch.Start();

        _store = NotebookStore.Open(NotebookStore.DefaultLibraryPath());

        TemplateCombo.ItemsSource = TemplateOptions;
        DefaultBrushCombo.ItemsSource = BrushOptions;
        DefaultTemplateCombo.ItemsSource = TemplateOptions;
        DefaultPageSizeCombo.ItemsSource = SizeOptions;

        BuildSwatchPanel(PenColorPanel, PenPalette, _penSwatches,
            () => _appSettings.DefaultPenColor, PickPenColour);
        BuildSwatchPanel(HighlighterColorPanel, HighlighterPalette, _highlighterSwatches,
            () => _appSettings.DefaultHighlighterColor, PickHighlighterColour);

        // Slider writes are batched until the gesture ends, so dragging never hammers the disk.
        PenThicknessSlider.AddHandler(Thumb.DragCompletedEvent,
            new DragCompletedEventHandler((_, _) => { if (IsLoaded) PersistSettings(); }));
        PenThicknessSlider.LostKeyboardFocus += (_, _) => { if (IsLoaded) PersistSettings(); };

        Loaded += MainWindow_Loaded;
        UpdateStatus();
    }

    private void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        LoadSettingsIntoUi();
        MigrateDraftIfNeeded();
        RefreshLibrary();

        if (_appSettings.RestoreLastNotebook &&
            Guid.TryParse(_appSettings.LastNotebookId, out Guid lastId) &&
            _store.ListNotebooks().Any(n => n.Id == lastId))
        {
            OpenNotebook(lastId);
        }
        else
        {
            ShowLibraryView();
        }

        _startupComplete = true;
        SearchBox.Focus();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        _saveDebounce.Stop();
        FlushSave();
        PersistSettings();
        base.OnClosing(e);
    }

    protected override void OnClosed(EventArgs e)
    {
        _themeWatch.Stop();
        _statusTimer.Stop();
        _saveDebounce.Stop();
        ThemeManager.ThemeChanged -= OnThemeChanged;
        _diagnostics?.Close();
        _diag.Dispose();
        _store.Dispose();
        base.OnClosed(e);
    }

    // ═════════════════════════════════════════════════════════════════════════
    // Settings: load, apply, persist
    // ═════════════════════════════════════════════════════════════════════════

    private void PersistSettings()
    {
        try
        {
            _settingsStore.Save(_appSettings);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A read-only profile must not break the session; the next write retries.
        }
    }

    private void LoadSettingsIntoUi()
    {
        _loadingSettings = true;
        try
        {
            UpdateThemeButtons();

            DefaultBrushCombo.SelectedItem =
                BrushOptions.FirstOrDefault(o => string.Equals(o.Name, _appSettings.DefaultTool, StringComparison.OrdinalIgnoreCase))
                ?? BrushOptions.FirstOrDefault(o => o.Value.ToString() == _appSettings.DefaultTool)
                ?? BrushOptions[0];

            DefaultTemplateCombo.SelectedItem =
                TemplateOptions.FirstOrDefault(o => string.Equals(o.Name, _appSettings.DefaultPageTemplate, StringComparison.OrdinalIgnoreCase))
                ?? TemplateOptions.FirstOrDefault(o => o.Value.ToString() == _appSettings.DefaultPageTemplate)
                ?? TemplateOptions[1];

            DefaultPageSizeCombo.SelectedItem =
                SizeOptions.FirstOrDefault(o => string.Equals(o.Value, _appSettings.DefaultPageSize, StringComparison.OrdinalIgnoreCase))
                ?? SizeOptions[0];

            PenThicknessSlider.Value = ClampThickness(_appSettings.DefaultPenThickness);
            PenThicknessLabel.Text = PenThicknessSlider.Value.ToString("0.#");
            DefaultFolderBox.Text = _appSettings.DefaultNotebookFolder ?? "";
            RestoreLastCheck.IsChecked = _appSettings.RestoreLastNotebook;
            StoragePathBox.Text = _store.DatabasePath;

            VersionText.Text = "Version " + AppVersion();
            SidebarVersion.Text = "Local-first · v" + AppVersion();

            UpdateSwatchSelection(_penSwatches, _appSettings.DefaultPenColor);
            UpdateSwatchSelection(_highlighterSwatches, _appSettings.DefaultHighlighterColor);
            RefreshStats();
        }
        finally
        {
            _loadingSettings = false;
        }
    }

    private void RefreshStats()
    {
        if (StatsText is null) return;
        LibraryStats stats = _store.GetStats();
        StatsText.Text =
            $"{stats.Notebooks} {Plural(stats.Notebooks, "notebook", "notebooks")} · " +
            $"{stats.Pages} {Plural(stats.Pages, "page", "pages")} · " +
            $"{stats.TrashedNotebooks} in Trash · {FormatBytes(stats.DatabaseBytes)}";

        SettingsEmptyTrashButton.IsEnabled = stats.TrashedNotebooks > 0;
        SettingsEmptyTrashButton.ToolTip = stats.TrashedNotebooks > 0
            ? $"Permanently delete {stats.TrashedNotebooks} trashed {Plural(stats.TrashedNotebooks, "notebook", "notebooks")}"
            : "Trash is already empty";
    }

    private static string AppVersion()
    {
        Version? version = Assembly.GetExecutingAssembly().GetName().Version;
        return version is null ? "0.2.0" : version.ToString(3);
    }

    private void RefreshStatus()
    {
        StatusPressure.Text = _diag.PacketCount == 0
            ? "pressure: —"
            : $"pressure: {_diag.LastPressure:P0}  ({_diag.LastSource})";
        StatusRate.Text = $"report rate: {(_diag.ReportHz > 0 ? $"{_diag.ReportHz:F0} Hz" : "—")}";
    }

    // ═════════════════════════════════════════════════════════════════════════
    // Theme
    // ═════════════════════════════════════════════════════════════════════════

    private void OnThemeChanged() => UpdateThemeButtons();

    private void UpdateThemeButtons()
    {
        if (ThemeLightBtn is null) return;
        var normal = (Style)FindResource("SegmentButton");
        var active = (Style)FindResource("SegmentButtonActive");
        ThemeLightBtn.Style = IsTheme("Light") ? active : normal;
        ThemeDarkBtn.Style = IsTheme("Dark") ? active : normal;
        ThemeSystemBtn.Style = IsTheme("System") ? active : normal;
    }

    private bool IsTheme(string value) =>
        string.Equals(_appSettings.Theme, value, StringComparison.OrdinalIgnoreCase);

    private void Theme_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string theme }) return;
        _appSettings.Theme = theme;
        ThemeManager.Apply(theme);
        PersistSettings();
    }

    // ═════════════════════════════════════════════════════════════════════════
    // Editor defaults
    // ═════════════════════════════════════════════════════════════════════════

    private void ApplyEditorDefaults()
    {
        BrushKind kind = Enum.TryParse(_appSettings.DefaultTool, true, out BrushKind parsed)
            ? parsed
            : BrushKind.FineTip;

        _brush.Kind = kind;
        _brush.Color = kind == BrushKind.Highlighter ? HighlighterColour() : PenColour();
        _brush.Thickness = kind == BrushKind.Highlighter
            ? HighlighterThickness()
            : ClampThickness(_appSettings.DefaultPenThickness);
        _brush.Opacity = kind == BrushKind.Highlighter ? 0.45 : 1.0;

        _brushIndex = Math.Max(0, _brushes.FindIndex(b => b.Kind == kind));
        Surface.SetBrush(_brush);
        SetTool(ToolMode.Draw);
        SyncEditorControls();
    }

    private void SyncEditorControls()
    {
        SizeSlider.Value = ClampThickness(_brush.Thickness);
        SizeLabel.Text = _brush.Thickness.ToString("0.#");
        BrushLabel.Text = BrushName(_brush.Kind);
        UpdateColorSwatch();
    }

    private void UpdateColorSwatch()
    {
        RgbaColor c = _brush.Color;
        ColorSwatch.Background = new SolidColorBrush(Color.FromArgb(c.A, c.R, c.G, c.B));
    }

    private void SetTool(ToolMode tool)
    {
        Surface.SetTool(tool);
        BtnPen.Style = tool == ToolMode.Draw
            ? (Style)FindResource("ActiveToolButton")
            : (Style)FindResource("ToolButton");
        BtnEraser.Style = tool == ToolMode.Draw
            ? (Style)FindResource("ToolButton")
            : (Style)FindResource("ActiveToolButton");

        StatusTool.Text = "tool: " + tool switch
        {
            ToolMode.Draw => _brush.Kind.ToString().ToLowerInvariant(),
            ToolMode.EraseStroke => "eraser (stroke)",
            _ => "eraser (pixel)",
        };
    }

    private void Pen_Click(object sender, RoutedEventArgs e) => SetTool(ToolMode.Draw);

    private void Eraser_Click(object sender, RoutedEventArgs e)
    {
        ToolMode next = Surface.Tool == ToolMode.EraseStroke ? ToolMode.ErasePixel
                       : Surface.Tool == ToolMode.ErasePixel ? ToolMode.Draw
                       : ToolMode.EraseStroke;
        SetTool(next);
    }

    private void Brush_Click(object sender, RoutedEventArgs e)
    {
        if (_brushes.Count == 0) return;
        _brushIndex = (_brushIndex + 1) % _brushes.Count;
        BrushKind kind = _brushes[_brushIndex].Kind;

        bool wasHighlighter = _brush.Kind == BrushKind.Highlighter;
        _brush.Kind = kind;
        _brush.Opacity = kind == BrushKind.Highlighter ? 0.45 : 1.0;
        if (kind == BrushKind.Highlighter)
            _brush.Color = HighlighterColour();
        else if (wasHighlighter)
            _brush.Color = PenColour();
        _brush.Thickness = kind == BrushKind.Highlighter
            ? HighlighterThickness()
            : ClampThickness(_appSettings.DefaultPenThickness);

        Surface.SetBrush(_brush);
        SetTool(ToolMode.Draw);
        SyncEditorControls();
    }

    private void SizeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!IsLoaded) return;
        _brush.Thickness = ClampThickness(SizeSlider.Value);
        SizeLabel.Text = _brush.Thickness.ToString("0.#");
        Surface.SetBrush(_brush);
    }

    private void Color_Click(object sender, RoutedEventArgs e)
    {
        _colorPopup ??= BuildColorPopup();
        _colorPopup.IsOpen = true;
    }

    private Popup BuildColorPopup()
    {
        var panel = new WrapPanel { Width = 158, Margin = new Thickness(9) };
        foreach (string hex in PenPalette)
        {
            var dot = new Border
            {
                Width = 26,
                Height = 26,
                CornerRadius = new CornerRadius(13),
                Background = BrushFromHex(hex),
                BorderBrush = (Brush)FindResource("BorderBrush"),
                BorderThickness = new Thickness(1),
            };
            var button = new Button
            {
                Style = (Style)FindResource("ToolButton"),
                Width = 38,
                Height = 38,
                Padding = new Thickness(0),
                Content = dot,
                ToolTip = "Use this ink colour",
                Tag = hex,
            };
            button.Click += (_, _) =>
            {
                PickPenColour(hex);
                _colorPopup!.IsOpen = false;
            };
            panel.Children.Add(button);
        }

        return new Popup
        {
            PlacementTarget = BtnColor,
            Placement = PlacementMode.Bottom,
            StaysOpen = false,
            AllowsTransparency = true,
            Child = new Border
            {
                Background = (Brush)FindResource("SurfaceBrush"),
                BorderBrush = (Brush)FindResource("BorderBrush"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Child = panel,
            },
        };
    }

    private void PickPenColour(string hex)
    {
        _appSettings.DefaultPenColor = hex;
        PersistSettings();
        if (_brush.Kind != BrushKind.Highlighter)
        {
            _brush.Color = ParseColour(hex, _brush.Color);
            Surface.SetBrush(_brush);
            SetTool(ToolMode.Draw);
            SyncEditorControls();
        }
        UpdateSwatchSelection(_penSwatches, hex);
    }

    private void PickHighlighterColour(string hex)
    {
        _appSettings.DefaultHighlighterColor = hex;
        PersistSettings();
        if (_brush.Kind == BrushKind.Highlighter)
        {
            _brush.Color = ParseColour(hex, _brush.Color);
            Surface.SetBrush(_brush);
            SyncEditorControls();
        }
        UpdateSwatchSelection(_highlighterSwatches, hex);
    }

    private void BuildSwatchPanel(StackPanel panel, IReadOnlyList<string> colours,
        List<(Button Button, string Hex)> store, Func<string?> selected, Action<string> pick)
    {
        panel.Children.Clear();
        store.Clear();

        foreach (string hex in colours)
        {
            var dot = new Border
            {
                Width = 18,
                Height = 18,
                CornerRadius = new CornerRadius(9),
                Background = BrushFromHex(hex),
                BorderBrush = (Brush)FindResource("BorderBrush"),
                BorderThickness = new Thickness(1),
            };
            var button = new Button
            {
                Style = (Style)FindResource("ToolButton"),
                Width = 34,
                Height = 34,
                Padding = new Thickness(0),
                Content = dot,
                ToolTip = hex,
                Tag = hex,
            };
            button.Click += (_, _) => pick(hex);
            panel.Children.Add(button);
            store.Add((button, hex));
        }

        UpdateSwatchSelection(store, selected());
    }

    private void UpdateSwatchSelection(List<(Button Button, string Hex)> swatches, string? selected)
    {
        if (swatches.Count == 0) return;
        var normal = (Style)FindResource("ToolButton");
        var active = (Style)FindResource("ActiveToolButton");
        foreach ((Button button, string hex) in swatches)
            button.Style = string.Equals(hex, selected, StringComparison.OrdinalIgnoreCase) ? active : normal;
    }

    private void DefaultBrushCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loadingSettings || !IsLoaded) return;
        if (DefaultBrushCombo.SelectedItem is not Option<BrushKind> option) return;
        _appSettings.DefaultTool = option.Value.ToString();
        PersistSettings();
        ApplyEditorDefaults();
    }

    private void PenThicknessSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loadingSettings || !IsLoaded) return;
        _appSettings.DefaultPenThickness = ClampThickness(PenThicknessSlider.Value);
        PenThicknessLabel.Text = _appSettings.DefaultPenThickness.ToString("0.#");

        if (_brush.Kind != BrushKind.Highlighter)
        {
            _brush.Thickness = _appSettings.DefaultPenThickness;
            Surface.SetBrush(_brush);
            SizeSlider.Value = _brush.Thickness;
            SizeLabel.Text = _brush.Thickness.ToString("0.#");
        }

        // A click on the slider track moves the thumb without raising DragCompleted
        // and without the slider ever holding keyboard focus, so the value must be
        // written here or it silently reverts on the next launch.
        PersistSettings();
    }

    private void DefaultTemplateCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loadingSettings || !IsLoaded) return;
        if (DefaultTemplateCombo.SelectedItem is not Option<PageTemplate> option) return;
        _appSettings.DefaultPageTemplate = option.Value.ToString();
        PersistSettings();
    }

    private void DefaultPageSizeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loadingSettings || !IsLoaded) return;
        if (DefaultPageSizeCombo.SelectedItem is not Option<string> option) return;
        _appSettings.DefaultPageSize = option.Value;
        PersistSettings();
    }

    private void DefaultFolderBox_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (_loadingSettings || !IsLoaded) return;
        CommitDefaultFolder();
    }

    private void DefaultFolderBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        CommitDefaultFolder();
        Keyboard.ClearFocus();
        e.Handled = true;
    }

    private void CommitDefaultFolder()
    {
        string folder = NotebookStore.NormalizeFolder(DefaultFolderBox.Text);
        DefaultFolderBox.Text = folder;
        _appSettings.DefaultNotebookFolder = folder;
        if (folder.Length > 0) _store.CreateFolder(folder);
        PersistSettings();
        RefreshLibrary();
    }

    private void RestoreLastCheck_Click(object sender, RoutedEventArgs e)
    {
        if (_loadingSettings) return;
        _appSettings.RestoreLastNotebook = RestoreLastCheck.IsChecked == true;
        PersistSettings();
    }

    // ═════════════════════════════════════════════════════════════════════════
    // Navigation between library, settings and workspace
    // ═════════════════════════════════════════════════════════════════════════

    /// <summary>How long the brand mark takes to travel between its two homes.</summary>
    private static readonly TimeSpan BrandFlightDuration = TimeSpan.FromMilliseconds(1600);

    /// <summary>
    /// True when the mark may fly: the window is on screen, the first navigation
    /// is done, and Windows has not been asked to reduce motion.
    /// </summary>
    private bool CanFlyBrand =>
        _startupComplete && IsVisible && SystemParameters.ClientAreaAnimation;

    private void ShowLibraryView()
    {
        FlushSave();
        _settingsVisible = false;

        bool fromWorkspace = WorkspaceGrid.Visibility == Visibility.Visible;

        void Swap()
        {
            WorkspaceGrid.Visibility = Visibility.Collapsed;
            LibraryGrid.Visibility = Visibility.Visible;
            LibraryContent.Visibility = Visibility.Visible;
            SettingsView.Visibility = Visibility.Collapsed;
            Title = "InkFlow";
            TitleText.Text = string.Empty;
            TitleText.Visibility = Visibility.Collapsed;
        }

        if (fromWorkspace)
            FlyBrand(TitleLogo, BrandLogo, noteOpen: false, Swap);
        else
        {
            Swap();
            SettleBrand(noteOpen: false);
        }

        UpdateNavActive();
        RefreshLibrary();
    }

    private void ShowSettings()
    {
        FlushSave();
        _settingsVisible = true;
        WorkspaceGrid.Visibility = Visibility.Collapsed;
        LibraryGrid.Visibility = Visibility.Visible;
        LibraryContent.Visibility = Visibility.Collapsed;
        SettingsView.Visibility = Visibility.Visible;
        SettleBrand(noteOpen: false);
        Title = "InkFlow — Settings";
        TitleText.Text = string.Empty;
        TitleText.Visibility = Visibility.Collapsed;
        LoadSettingsIntoUi();
        UpdateNavActive();
    }

    private void ShowWorkspace()
    {
        _settingsVisible = false;

        bool fromLibrary = LibraryGrid.Visibility == Visibility.Visible
                           && LibraryContent.Visibility == Visibility.Visible;

        void Swap()
        {
            LibraryGrid.Visibility = Visibility.Collapsed;
            WorkspaceGrid.Visibility = Visibility.Visible;
        }

        if (fromLibrary)
            FlyBrand(BrandLogo, TitleLogo, noteOpen: true, Swap);
        else
        {
            Swap();
            SettleBrand(noteOpen: true);
        }

        TitleText.Visibility = Visibility.Visible;
        UpdateTitle();
        Surface.Focus();
    }

    /// <summary>
    /// Carries the one brand mark from <paramref name="from"/> to
    /// <paramref name="to"/>, switching the view in between so the two
    /// placements are never on screen together. Both endpoints are hidden for
    /// the duration; a single vector copy travels between their exact bounds.
    /// </summary>
    private void FlyBrand(FrameworkElement from, FrameworkElement to, bool noteOpen, Action swapViews)
    {
        if (!CanFlyBrand)
        {
            swapViews();
            SettleBrand(noteOpen);
            return;
        }

        Rect fromBounds = BoundsInRoot(from);

        // Hide both ends before the switch so only the flying copy is visible.
        from.Visibility = Visibility.Hidden;
        to.Visibility = Visibility.Hidden;
        swapViews();

        // Hidden elements still take part in layout; this gives the newly shown
        // endpoint its real size and position before it is measured.
        UpdateLayout();
        Rect toBounds = BoundsInRoot(to);

        if (fromBounds.IsEmpty || toBounds.IsEmpty ||
            fromBounds.Width <= 0 || toBounds.Width <= 0)
        {
            SettleBrand(noteOpen);
            return;
        }

        int flight = ++_brandFlight;

        BrandFlightLogo.Width = fromBounds.Width;
        BrandFlightLogo.Height = fromBounds.Height;
        Canvas.SetLeft(BrandFlightLogo, fromBounds.X);
        Canvas.SetTop(BrandFlightLogo, fromBounds.Y);
        BrandFlightLogo.Visibility = Visibility.Visible;
        BrandFlightLayer.Visibility = Visibility.Visible;

        var scale = new ScaleTransform(1, 1);
        var move = new TranslateTransform();
        BrandFlightLogo.RenderTransform = new TransformGroup { Children = { scale, move } };

        double ratio = toBounds.Width / fromBounds.Width;
        Point fromCentre = new(fromBounds.X + fromBounds.Width / 2,
                               fromBounds.Y + fromBounds.Height / 2);
        Point toCentre = new(toBounds.X + toBounds.Width / 2,
                             toBounds.Y + toBounds.Height / 2);

        var ease = new CubicEase { EasingMode = EasingMode.EaseInOut };
        var scaleX = new DoubleAnimation(1, ratio, BrandFlightDuration) { EasingFunction = ease };
        var scaleY = new DoubleAnimation(1, ratio, BrandFlightDuration) { EasingFunction = ease };
        var moveX = new DoubleAnimation(0, toCentre.X - fromCentre.X, BrandFlightDuration) { EasingFunction = ease };
        var moveY = new DoubleAnimation(0, toCentre.Y - fromCentre.Y, BrandFlightDuration) { EasingFunction = ease };
        moveY.Completed += (_, _) =>
        {
            if (flight != _brandFlight) return;
            SettleBrand(noteOpen);
        };

        scale.BeginAnimation(ScaleTransform.ScaleXProperty, scaleX);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, scaleY);
        move.BeginAnimation(TranslateTransform.XProperty, moveX);
        move.BeginAnimation(TranslateTransform.YProperty, moveY);
    }

    /// <summary>
    /// Puts the mark in its resting place for the current view and cancels any
    /// flight still in the air. The library shows only the large sidebar mark;
    /// the small title-bar mark exists only while a note is open.
    /// </summary>
    private void SettleBrand(bool noteOpen)
    {
        _brandFlight++;
        BrandFlightLogo.Visibility = Visibility.Collapsed;
        BrandFlightLayer.Visibility = Visibility.Collapsed;
        BrandFlightLogo.RenderTransform = null;
        BrandLogo.Visibility = noteOpen ? Visibility.Hidden : Visibility.Visible;
        TitleLogo.Visibility = noteOpen ? Visibility.Visible : Visibility.Collapsed;
    }

    private Rect BoundsInRoot(FrameworkElement element)
    {
        try
        {
            Point origin = element.TransformToAncestor(RootGrid).Transform(new Point(0, 0));
            return new Rect(origin, element.RenderSize);
        }
        catch (InvalidOperationException)
        {
            return Rect.Empty;
        }
    }

    private void UpdateNavActive()
    {
        if (NavAllBtn is null) return;
        string active = _settingsVisible ? "Settings" : _libraryFilter;
        var normal = (Style)FindResource("NavItem");
        var activeStyle = (Style)FindResource("NavItemActive");

        foreach ((string key, Button button) in new[]
        {
            ("All", NavAllBtn), ("Recent", NavRecentBtn), ("Favorites", NavFavoritesBtn),
            ("Folders", NavFoldersBtn), ("Trash", NavTrashBtn), ("Settings", NavSettingsBtn),
        })
        {
            button.Style = key == active ? activeStyle : normal;
        }
    }

    private void NavAll_Click(object sender, RoutedEventArgs e) => ShowFilter("All");
    private void NavRecent_Click(object sender, RoutedEventArgs e) => ShowFilter("Recent");
    private void NavFavorites_Click(object sender, RoutedEventArgs e) => ShowFilter("Favorites");
    private void NavFolders_Click(object sender, RoutedEventArgs e) => ShowFilter("Folders");
    private void NavTrash_Click(object sender, RoutedEventArgs e) => ShowFilter("Trash");
    private void NavSettings_Click(object sender, RoutedEventArgs e) => ShowSettings();
    private void SettingsBack_Click(object sender, RoutedEventArgs e) => ShowLibraryView();

    private void ShowFilter(string filter)
    {
        _libraryFilter = filter;
        _settingsVisible = false;
        WorkspaceGrid.Visibility = Visibility.Collapsed;
        LibraryGrid.Visibility = Visibility.Visible;
        LibraryContent.Visibility = Visibility.Visible;
        SettingsView.Visibility = Visibility.Collapsed;
        SettleBrand(noteOpen: false);
        Title = "InkFlow";
        TitleText.Text = string.Empty;
        TitleText.Visibility = Visibility.Collapsed;
        UpdateNavActive();
        RefreshLibrary();
    }

    private void Library_Click(object sender, RoutedEventArgs e) => ShowLibraryView();

    // The brand mark doubles as a Home button in the title bar, sidebar and About.
    private void Logo_Click(object sender, RoutedEventArgs e) => ShowLibraryView();

    private void CreateNotebook_Click(object sender, RoutedEventArgs e)
    {
        string? title = Dialogs.AskText(this, "New notebook", "Notebook title", "Untitled notebook", "Create");
        if (title is null) return;

        string folder = _libraryFilter == "Folders"
            ? _currentFolder
            : NotebookStore.NormalizeFolder(_appSettings.DefaultNotebookFolder);

        Notebook notebook = _store.CreateNotebook(title, DefaultTemplate(), DefaultPageSize(), folder);
        OpenNotebook(notebook.Id);
    }

    // ═════════════════════════════════════════════════════════════════════════
    // Library
    // ═════════════════════════════════════════════════════════════════════════

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (SearchPlaceholder is null) return;
        SearchPlaceholder.Visibility = string.IsNullOrEmpty(SearchBox.Text)
            ? Visibility.Visible
            : Visibility.Collapsed;
        if (IsLoaded) RefreshLibrary();
    }

    private void RefreshLibrary()
    {
        if (!IsLoaded || NotebookList is null) return;

        List<NotebookSummary> live = _store.ListNotebooks();
        List<NotebookSummary> trash = _store.ListTrash();
        List<string> folders = _store.ListFolders();

        if (_libraryFilter == "Folders" && _currentFolder.Length > 0 && !folders.Contains(_currentFolder))
            _currentFolder = "";

        DateTimeOffset now = DateTimeOffset.UtcNow;
        List<NotebookSummary> recent = live
            .Where(n => now - Activity(n) < TimeSpan.FromDays(30))
            .OrderByDescending(Activity)
            .ToList();

        NavAllCount.Text = live.Count.ToString();
        NavRecentCount.Text = recent.Count.ToString();
        NavFavCount.Text = live.Count(n => n.Favorite).ToString();
        NavFolderCount.Text = folders.Count.ToString();
        NavTrashCount.Text = trash.Count.ToString();

        IEnumerable<NotebookSummary> items = _libraryFilter switch
        {
            "Recent" => recent,
            "Favorites" => live.Where(n => n.Favorite)
                               .OrderBy(n => n.Title, StringComparer.CurrentCultureIgnoreCase),
            "Folders" => live.Where(n => n.Folder == _currentFolder)
                             .OrderBy(n => n.Title, StringComparer.CurrentCultureIgnoreCase),
            "Trash" => trash,
            _ => live.OrderByDescending(n => n.Favorite)
                     .ThenByDescending(n => n.ModifiedUtc),
        };

        string search = SearchBox.Text.Trim();
        if (search.Length > 0)
        {
            items = items.Where(n =>
                n.Title.Contains(search, StringComparison.CurrentCultureIgnoreCase) ||
                n.Folder.Contains(search, StringComparison.CurrentCultureIgnoreCase));
        }

        List<NotebookCard> cards = items.Select(ToCard).ToList();
        NotebookList.ItemsSource = cards;
        NotebookList.Visibility = cards.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        EmptyStatePanel.Visibility = cards.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        UpdateFolderBar(folders, live);

        LibraryTitle.Text = _libraryFilter switch
        {
            "Recent" => "Recent",
            "Favorites" => "Favorites",
            "Folders" => "Folders",
            "Trash" => "Trash",
            _ => "All Notes",
        };

        int folderCount = folders.Count;
        string folderPrefix = _currentFolder.Length == 0 ? "" : _currentFolder + "/";
        int directFolders = folders.Count(f =>
            f.Length > folderPrefix.Length &&
            f.StartsWith(folderPrefix, StringComparison.Ordinal) &&
            !f[folderPrefix.Length..].Contains('/'));

        LibrarySubtitle.Text = _libraryFilter switch
        {
            "Recent" => $"{recent.Count} opened or edited in the last 30 days · newest first",
            "Favorites" => $"{live.Count(n => n.Favorite)} starred {Plural(live.Count(n => n.Favorite), "notebook", "notebooks")}",
            "Folders" => (_currentFolder.Length == 0 ? "Top level" : _currentFolder) +
                         $" · {cards.Count} {Plural(cards.Count, "notebook", "notebooks")}" +
                         $" · {directFolders} {Plural(directFolders, "folder", "folders")}",
            "Trash" => "Deleted notebooks stay here until you restore or remove them",
            _ => $"{live.Count} {Plural(live.Count, "notebook", "notebooks")}" +
                 (folderCount > 0 ? $" · {folderCount} {Plural(folderCount, "folder", "folders")}" : ""),
        };

        EmptyTrashButton.Visibility = _libraryFilter == "Trash" && trash.Count > 0
            ? Visibility.Visible
            : Visibility.Collapsed;
        NewNotebookButton.Visibility = _libraryFilter == "Trash"
            ? Visibility.Collapsed
            : Visibility.Visible;

        if (cards.Count == 0)
        {
            if (search.Length > 0)
                SetEmptyState("IcoSearch", "No matches", $"Nothing matches “{search}”.", "Clear search", "clear-search");
            else if (_libraryFilter == "Recent")
                SetEmptyState("IcoClock", "Nothing recent",
                    "Notebooks you open or edit will appear here for 30 days.", "Browse all notes", "all");
            else if (_libraryFilter == "Favorites")
                SetEmptyState("IcoStar", "No favorites yet",
                    "Use a notebook's menu to add it to Favorites.", "Browse all notes", "all");
            else if (_libraryFilter == "Folders")
                SetEmptyState("IcoFolder", "This folder is empty",
                    "Create a notebook here, or move one in from All Notes.", "New notebook", "new");
            else if (_libraryFilter == "Trash")
                SetEmptyState("IcoTrash", "Trash is empty",
                    "Notebooks you delete are kept here and can be restored.");
            else
                SetEmptyState("IcoBook", "No notebooks yet",
                    "Create your first notebook to start writing.", "New notebook", "new");
        }
    }

    private static DateTimeOffset Activity(NotebookSummary summary) =>
        summary.LastOpenedUtc is { } opened && opened > summary.ModifiedUtc
            ? opened
            : summary.ModifiedUtc;

    private NotebookCard ToCard(NotebookSummary summary)
    {
        string activity;
        if (summary.DeletedUtc is { } deleted)
            activity = "Deleted " + Humanize(deleted);
        else if (summary.LastOpenedUtc is { } opened && opened >= summary.ModifiedUtc)
            activity = "Opened " + Humanize(opened);
        else
            activity = "Edited " + Humanize(summary.ModifiedUtc);

        return new NotebookCard
        {
            Id = summary.Id,
            Title = summary.Title,
            PageCountText = $"{summary.PageCount} {Plural(summary.PageCount, "page", "pages")}",
            CoverBrush = CoverFor(summary.Id),
            Favorite = summary.Favorite,
            FolderLabel = summary.Folder,
            ActivityText = activity,
        };
    }

    private static Brush CoverFor(Guid id)
    {
        byte[] bytes = id.ToByteArray();
        int index = (bytes[0] + bytes[5] + bytes[10] + bytes[15]) % CoverPalette.Length;
        (string from, string to) = CoverPalette[index];
        var brush = new LinearGradientBrush(HexColour(from), HexColour(to), 45);
        brush.Freeze();
        return brush;
    }

    private void UpdateFolderBar(List<string> folders, List<NotebookSummary> live)
    {
        bool visible = _libraryFilter == "Folders";
        FolderBar.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        if (!visible) return;

        bool atRoot = _currentFolder.Length == 0;
        FolderPathText.Text = atRoot ? "All folders" : _currentFolder;

        FolderUpButton.IsEnabled = !atRoot;
        FolderUpButton.ToolTip = atRoot ? "You are already at the top level" : "Go up one folder";

        RenameFolderButton.IsEnabled = !atRoot;
        RenameFolderButton.ToolTip = atRoot ? "Open a folder to rename it" : "Rename the folder you are in";
        DeleteFolderButton.IsEnabled = !atRoot;
        DeleteFolderButton.ToolTip = atRoot
            ? "Open a folder to delete it"
            : "Delete this folder (notebooks are kept)";

        string prefix = atRoot ? "" : _currentFolder + "/";
        var chips = new List<FolderChipInfo>();
        foreach (string folder in folders)
        {
            if (folder.Length <= prefix.Length) continue;
            if (!folder.StartsWith(prefix, StringComparison.Ordinal)) continue;
            string remainder = folder[prefix.Length..];
            if (remainder.Contains('/')) continue;

            int count = live.Count(n => n.Folder == folder);
            chips.Add(new FolderChipInfo
            {
                Path = folder,
                Name = remainder,
                Tooltip = $"{folder} · {count} {Plural(count, "notebook", "notebooks")}",
                CountText = count.ToString(),
            });
        }
        FolderChips.ItemsSource = chips;
    }

    private void SetEmptyState(string iconKey, string title, string hint,
                               string? actionText = null, string? actionTag = null)
    {
        EmptyStateIcon.Data = (Geometry)FindResource(iconKey);
        EmptyState.Text = title;
        EmptyStateHint.Text = hint;

        if (actionText is null)
        {
            EmptyStateAction.Visibility = Visibility.Collapsed;
            EmptyStateAction.Tag = null;
            EmptyStateAction.Content = "";
        }
        else
        {
            EmptyStateAction.Visibility = Visibility.Visible;
            EmptyStateAction.Content = actionText;
            EmptyStateAction.Tag = actionTag;
        }
    }

    private void EmptyStateAction_Click(object sender, RoutedEventArgs e)
    {
        switch (EmptyStateAction.Tag as string)
        {
            case "new":
                if (_libraryFilter == "Folders") ShowFilter("Folders");
                CreateNotebook_Click(sender, e);
                break;
            case "all":
                ShowFilter("All");
                break;
            case "clear-search":
                SearchBox.Clear();
                SearchBox.Focus();
                break;
            case "empty-trash":
                EmptyTrash_Click(sender, e);
                break;
        }
    }

    private void NotebookCard_Click(object sender, MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: NotebookCard card } element) return;
        if (_libraryFilter == "Trash")
        {
            ShowCardMenu(element, card);
            e.Handled = true;
            return;
        }
        OpenNotebook(card.Id);
    }

    private void NotebookCard_RightClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: NotebookCard card } element) return;
        ShowCardMenu(element, card);
        e.Handled = true;
    }

    private void NotebookCard_KeyDown(object sender, KeyEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: NotebookCard card }) return;
        if (e.Key is not (Key.Enter or Key.Space)) return;
        if (_libraryFilter == "Trash") return;
        OpenNotebook(card.Id);
        e.Handled = true;
    }

    private void CardMenu_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: NotebookCard card } element)
            ShowCardMenu(element, card);
        e.Handled = true;
    }

    private void ShowCardMenu(FrameworkElement target, NotebookCard card)
    {
        var menu = new ContextMenu { PlacementTarget = target, Placement = PlacementMode.Bottom };

        if (_libraryFilter == "Trash")
        {
            menu.Items.Add(MenuAction("Restore", () => RestoreNotebookCard(card)));
            menu.Items.Add(new Separator());
            menu.Items.Add(MenuAction("Delete permanently", () => PurgeNotebookCard(card), danger: true));
        }
        else
        {
            var open = MenuAction("Open", () => OpenNotebook(card.Id), "Enter");
            open.IsEnabled = _store.ListNotebooks().Any(n => n.Id == card.Id);
            if (!open.IsEnabled) ToolTipService.SetToolTip(open, "Restore this notebook to open it");

            menu.Items.Add(open);
            menu.Items.Add(new Separator());
            menu.Items.Add(MenuAction("Rename…", () => RenameNotebookCard(card)));
            menu.Items.Add(MenuAction(card.Favorite ? "Remove from favorites" : "Add to favorites",
                () => ToggleFavorite(card)));
            menu.Items.Add(MenuAction("Move to folder…", () => MoveNotebookToFolder(card)));
            menu.Items.Add(MenuAction("Duplicate", () => DuplicateNotebookCard(card)));
            menu.Items.Add(new Separator());
            menu.Items.Add(MenuAction("Move to Trash", () => TrashNotebookCard(card), danger: true));
        }

        menu.IsOpen = true;
    }

    private MenuItem MenuAction(string header, Action action, string? gesture = null, bool danger = false)
    {
        var item = new MenuItem { Header = header };
        if (gesture is not null) item.InputGestureText = gesture;
        if (danger) item.Foreground = (Brush)FindResource("DangerBrush");
        item.Click += (_, _) => action();
        return item;
    }

    private void RenameNotebookCard(NotebookCard card)
    {
        string? title = Dialogs.AskText(this, "Rename notebook", "Notebook title", card.Title, "Rename");
        if (title is null) return;
        _store.RenameNotebook(card.Id, title);
        RefreshLibrary();
    }

    private void ToggleFavorite(NotebookCard card)
    {
        _store.SetNotebookFavorite(card.Id, !card.Favorite);
        RefreshLibrary();
    }

    private void DuplicateNotebookCard(NotebookCard card)
    {
        Notebook? copy = _store.DuplicateNotebook(card.Id);
        if (copy is null) return;
        RefreshLibrary();
    }

    private void TrashNotebookCard(NotebookCard card)
    {
        if (!Dialogs.Confirm(this,
                $"Move “{card.Title}” to Trash?\n\nIts pages are kept and you can restore it.",
                "Move to Trash", okText: "Move to Trash"))
            return;
        _store.TrashNotebook(card.Id);
        RefreshLibrary();
        RefreshStatsIfVisible();
    }

    private void RestoreNotebookCard(NotebookCard card)
    {
        _store.RestoreNotebook(card.Id);
        RefreshLibrary();
        RefreshStatsIfVisible();
    }

    private void PurgeNotebookCard(NotebookCard card)
    {
        if (!Dialogs.Confirm(this,
                $"Permanently delete “{card.Title}” and all of its pages?\n\nThis cannot be undone.",
                "Delete permanently", danger: true, okText: "Delete permanently"))
            return;
        _store.PurgeNotebook(card.Id);
        RefreshLibrary();
        RefreshStatsIfVisible();
    }

    private void MoveNotebookToFolder(NotebookCard card)
    {
        var options = new List<string> { TopLevelOption };
        options.AddRange(_store.ListFolders());
        options.Add(NewFolderOption);

        string? choice = Dialogs.Choose(this, "Move notebook", $"Move “{card.Title}” to:", options,
            card.FolderLabel.Length == 0 ? TopLevelOption : card.FolderLabel, "Move");
        if (choice is null) return;

        if (choice == NewFolderOption)
        {
            string? name = Dialogs.AskText(this, "New folder", "Folder name", "New folder", "Create",
                "Use / to nest folders, for example School/Math.");
            if (name is null) return;
            choice = NotebookStore.NormalizeFolder(name);
            if (choice.Length == 0) return;
            _store.CreateFolder(choice);
        }
        else if (choice == TopLevelOption)
        {
            choice = "";
        }

        _store.SetNotebookFolder(card.Id, choice);
        RefreshLibrary();
        RefreshStatsIfVisible();
    }

    private void RefreshStatsIfVisible()
    {
        if (_settingsVisible) RefreshStats();
    }

    // ═════════════════════════════════════════════════════════════════════════
    // Folders
    // ═════════════════════════════════════════════════════════════════════════

    private void FolderUp_Click(object sender, RoutedEventArgs e)
    {
        if (_currentFolder.Length == 0) return;
        int slash = _currentFolder.LastIndexOf('/');
        _currentFolder = slash < 0 ? "" : _currentFolder[..slash];
        RefreshLibrary();
    }

    private void FolderChip_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string path })
        {
            _currentFolder = path;
            RefreshLibrary();
        }
    }

    private void NewFolder_Click(object sender, RoutedEventArgs e)
    {
        string? name = Dialogs.AskText(this, "New folder", "Folder name", "New folder", "Create",
            "Use / to nest folders, for example School/Math.");
        if (name is null) return;

        string path = NotebookStore.NormalizeFolder(
            _currentFolder.Length == 0 ? name : _currentFolder + "/" + name);
        if (path.Length == 0) return;

        _store.CreateFolder(path);
        _currentFolder = path;
        RefreshLibrary();
    }

    private void RenameFolder_Click(object sender, RoutedEventArgs e)
    {
        if (_currentFolder.Length == 0) return;

        int slash = _currentFolder.LastIndexOf('/');
        string leaf = slash < 0 ? _currentFolder : _currentFolder[(slash + 1)..];
        string parent = slash < 0 ? "" : _currentFolder[..slash];

        string? name = Dialogs.AskText(this, "Rename folder", "New folder name", leaf, "Rename");
        if (name is null) return;

        string normalized = NotebookStore.NormalizeFolder(name);
        if (normalized.Contains('/'))
        {
            Dialogs.Info(this, "Rename one folder at a time; the name cannot contain /.",
                "Rename folder");
            return;
        }
        if (normalized.Length == 0) return;

        if (!_store.RenameFolder(_currentFolder, normalized)) return;
        _currentFolder = parent.Length == 0 ? normalized : parent + "/" + normalized;
        RefreshLibrary();
    }

    private void DeleteFolder_Click(object sender, RoutedEventArgs e)
    {
        if (_currentFolder.Length == 0) return;
        int slash = _currentFolder.LastIndexOf('/');
        string parent = slash < 0 ? "" : _currentFolder[..slash];

        if (!Dialogs.Confirm(this,
                $"Delete the folder “{_currentFolder}”?\n\nNotebooks inside move to the parent folder; no notes are deleted.",
                "Delete folder", danger: true, okText: "Delete folder"))
            return;

        _store.DeleteFolder(_currentFolder);
        _currentFolder = parent;
        RefreshLibrary();
    }

    // ═════════════════════════════════════════════════════════════════════════
    // Trash
    // ═════════════════════════════════════════════════════════════════════════

    private void EmptyTrash_Click(object sender, RoutedEventArgs e)
    {
        int count = _store.ListTrash().Count;
        if (count == 0)
        {
            RefreshLibrary();
            return;
        }

        if (!Dialogs.Confirm(this,
                $"Permanently delete {count} {Plural(count, "notebook", "notebooks")} from Trash?\n\nThis cannot be undone.",
                "Empty Trash", danger: true, okText: "Empty Trash"))
            return;

        _store.EmptyTrash();
        RefreshLibrary();
        RefreshStats();
    }

    // ═════════════════════════════════════════════════════════════════════════
    // Opening notebooks and page lifecycle
    // ═════════════════════════════════════════════════════════════════════════

    private void OpenNotebook(Guid id)
    {
        if (!_store.ListNotebooks().Any(n => n.Id == id))
        {
            RefreshLibrary();
            return;
        }

        if (_notebook is not null && _notebook.Id != id) FlushSave();

        if (_notebook?.Id != id)
        {
            Notebook? loaded = _store.LoadNotebook(id);
            if (loaded is null) { RefreshLibrary(); return; }
            _notebook = loaded;
            _pageIndex = 0;
        }

        _store.MarkOpened(id);
        _appSettings.LastNotebookId = id.ToString();
        PersistSettings();

        ShowWorkspace();
        LoadCurrentPage();
    }

    private void LoadCurrentPage()
    {
        if (_notebook is null || _notebook.Pages.Count == 0) return;

        _pageIndex = Math.Clamp(_pageIndex, 0, _notebook.Pages.Count - 1);
        _loadingPage = true;
        try
        {
            DocPage page = _notebook.Pages[_pageIndex];

            Surface.LoadStrokes(StrokeCodec.Encode(page.Strokes));
            Surface.SetTemplate(page.Template);
            Surface.SetPageBackground(page.Background);
            ApplyPageGeometry(page);
            PageScroll.ScrollToTop();
            Surface.SetBrush(_brush);
            Surface.Undo.Clear();
            _dirty = false;

            TemplateCombo.SelectedItem = TemplateOptions.FirstOrDefault(o => o.Value == page.Template)
                                         ?? TemplateOptions[0];

            UpdateTitle();
            UpdateStatus();
            StatusSave.Text = "Saved";
        }
        finally
        {
            _loadingPage = false;
        }
    }

    /// <summary>
    /// Gives the sheet its real page bounds. Pages store their own size, but
    /// pages saved while the workspace was full-bleed can hold ink outside that
    /// size. The paper grows to contain that ink (the strokes themselves are
    /// never moved or scaled), so opening an old note cannot crop handwriting.
    /// The size is derived from the strokes and recomputed on every load, so
    /// this is not written to the page's metadata.
    /// </summary>
    private void ApplyPageGeometry(DocPage page)
    {
        PageSize size = PageGeometry.SizeThatFitsInk(page);
        if (size != page.Size)
            page.Size = size;

        // Both the sheet and the surface work in page coordinates. The zoom
        // transform only scales the rendered result, so input and ink stay aligned.
        PageSheet.Width = size.Width;
        PageSheet.Height = size.Height;
        Surface.Width = size.Width;
        Surface.Height = size.Height;
        ApplyZoom();
    }

    private enum ZoomMode { BestFit, FitWidth, Actual, Custom }

    private ZoomMode _zoomMode = ZoomMode.BestFit;
    private double _customZoom = 1.0;
    private const double PageMargin = 24;
    private const double MinZoom = 0.25;
    private const double MaxZoom = 4.0;

    private double CurrentZoom()
    {
        if (PageSheet.Width <= 0 || PageSheet.Height <= 0) return 1.0;
        double availW = Math.Max(1, PageScroll.ViewportWidth - PageMargin * 2);
        double availH = Math.Max(1, PageScroll.ViewportHeight - PageMargin * 2);
        return _zoomMode switch
        {
            ZoomMode.BestFit => Math.Min(availW / PageSheet.Width, availH / PageSheet.Height),
            ZoomMode.FitWidth => availW / PageSheet.Width,
            ZoomMode.Actual => 1.0,
            _ => _customZoom,
        };
    }

    private void ApplyZoom(bool keepCentre = false)
    {
        if (PageSheet is null || PageScale is null) return;
        double z = Math.Clamp(CurrentZoom(), MinZoom, MaxZoom);
        double oldZ = PageScale.ScaleX;
        if (Math.Abs(oldZ - z) < 0.0001) return;

        double cx = PageScroll.HorizontalOffset + PageScroll.ViewportWidth / 2;
        double cy = PageScroll.VerticalOffset + PageScroll.ViewportHeight / 2;

        PageScale.ScaleX = z;
        PageScale.ScaleY = z;
        if (ZoomLabel is not null)
            ZoomLabel.Text = $"{Math.Round(z * 100)}%";

        if (keepCentre && oldZ > 0)
        {
            double ratio = z / oldZ;
            PageScroll.UpdateLayout();
            PageScroll.ScrollToHorizontalOffset(Math.Max(0, cx * ratio - PageScroll.ViewportWidth / 2));
            PageScroll.ScrollToVerticalOffset(Math.Max(0, cy * ratio - PageScroll.ViewportHeight / 2));
        }
    }

    private void SetZoom(ZoomMode mode, double? custom = null)
    {
        _zoomMode = mode;
        if (custom is double c) _customZoom = c;
        ApplyZoom(keepCentre: true);
    }

    private void ZoomBestFit_Click(object sender, RoutedEventArgs e) => SetZoom(ZoomMode.BestFit);
    private void ZoomFitWidth_Click(object sender, RoutedEventArgs e) => SetZoom(ZoomMode.FitWidth);
    private void ZoomActual_Click(object sender, RoutedEventArgs e) => SetZoom(ZoomMode.Actual);
    private void ZoomIn_Click(object sender, RoutedEventArgs e) => StepZoom(1.25);
    private void ZoomOut_Click(object sender, RoutedEventArgs e) => StepZoom(1 / 1.25);

    private void StepZoom(double factor)
    {
        double applied = PageScale is null ? 1.0 : PageScale.ScaleX;
        SetZoom(ZoomMode.Custom, Math.Clamp(applied * factor, MinZoom, MaxZoom));
    }

    private void PageScroll_SizeChanged(object sender, SizeChangedEventArgs e) => ApplyZoom();


    private void UpdateTitle()
    {
        if (_notebook is null)
        {
            Title = "InkFlow";
            TitleText.Text = "InkFlow";
            return;
        }

        DocPage page = _notebook.Pages[_pageIndex];
        Title = $"InkFlow — {_notebook.Title} — {page.Title}";
        TitleText.Text = $"{_notebook.Title}  ·  {page.Title}";
        PageLabel.Text = $"Page {_pageIndex + 1} of {_notebook.Pages.Count}";

        PrevPageButton.IsEnabled = _pageIndex > 0;
        PrevPageButton.ToolTip = _pageIndex > 0 ? "Previous page (PgUp)" : "You are on the first page";
        NextPageButton.IsEnabled = _pageIndex < _notebook.Pages.Count - 1;
        NextPageButton.ToolTip = _pageIndex < _notebook.Pages.Count - 1
            ? "Next page (PgDn)"
            : "You are on the last page";
    }

    private void UpdateStatus()
    {
        if (StatusStrokes is null) return;
        StatusStrokes.Text = $"strokes: {Surface.Strokes.Count}";

        UndoButton.IsEnabled = Surface.Undo.CanUndo;
        UndoButton.ToolTip = Surface.Undo.CanUndo ? "Undo (Ctrl+Z)" : "Nothing to undo";
        RedoButton.IsEnabled = Surface.Undo.CanRedo;
        RedoButton.ToolTip = Surface.Undo.CanRedo ? "Redo (Ctrl+Y)" : "Nothing to redo";
        ClearButton.IsEnabled = Surface.Strokes.Count > 0;
        ClearButton.ToolTip = Surface.Strokes.Count > 0 ? "Clear this page" : "This page has no ink";

        if (!_dirty) StatusSave.Text = "Saved";
    }

    private void OnContentChanged()
    {
        if (_loadingPage) return;
        _dirty = true;
        StatusSave.Text = "Saving…";
        UpdateStatus();
        _saveDebounce.Stop();
        _saveDebounce.Start();
    }

    private void FlushSave()
    {
        _saveDebounce.Stop();
        SaveCurrentPage(force: true);
    }

    private void SaveCurrentPage(bool force = false)
    {
        if (_notebook is null || _notebook.Pages.Count == 0) return;
        if (!_dirty && !force) return;

        _pageIndex = Math.Clamp(_pageIndex, 0, _notebook.Pages.Count - 1);
        DocPage page = _notebook.Pages[_pageIndex];
        page.Strokes = new List<Stroke>(Surface.Strokes);
        page.ModifiedUtc = DateTimeOffset.UtcNow;

        try
        {
            _store.SavePageStrokes(page.Id, PageCodec.Encode(page), page.Strokes.Count);
            _notebook.ModifiedUtc = page.ModifiedUtc;
            _dirty = false;
            if (StatusSave is not null) StatusSave.Text = $"Saved {DateTime.Now:HH:mm:ss}";
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException
                                   or Microsoft.Data.Sqlite.SqliteException)
        {
            if (StatusSave is not null) StatusSave.Text = "Save failed — retrying";
        }
    }

    private void SwitchPage(int newIndex)
    {
        if (_notebook is null) return;
        if (newIndex < 0 || newIndex >= _notebook.Pages.Count) return;
        if (newIndex == _pageIndex) return;

        FlushSave();
        _pageIndex = newIndex;
        LoadCurrentPage();
    }

    private void PrevPage_Click(object sender, RoutedEventArgs e) => SwitchPage(_pageIndex - 1);
    private void NextPage_Click(object sender, RoutedEventArgs e) => SwitchPage(_pageIndex + 1);
    private void NewPage_Click(object sender, RoutedEventArgs e) => NewPage();

    private void NewPage()
    {
        if (_notebook is null) return;
        FlushSave();

        var page = new DocPage
        {
            Title = $"Page {_notebook.Pages.Count + 1}",
            Template = DefaultTemplate(),
            Size = DefaultPageSize(),
        };
        _store.AddPage(_notebook.Id, page);
        _notebook.Pages.Add(page);
        _pageIndex = _notebook.Pages.Count - 1;
        LoadCurrentPage();
    }

    private void TemplateCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || _notebook is null || _loadingPage) return;
        if (TemplateCombo.SelectedItem is not Option<PageTemplate> option) return;

        DocPage page = _notebook.Pages[_pageIndex];
        if (page.Template == option.Value) return;

        page.Template = option.Value;
        page.ModifiedUtc = DateTimeOffset.UtcNow;
        Surface.SetTemplate(option.Value);
        _dirty = true;
        SaveCurrentPage(force: true);
    }

    private void PageMenu_Click(object sender, RoutedEventArgs e)
    {
        if (_notebook is null) return;

        var menu = new ContextMenu { PlacementTarget = PageMenuButton, Placement = PlacementMode.Bottom };
        menu.Items.Add(MenuAction("New page", NewPage, "Ctrl+N"));
        menu.Items.Add(MenuAction("Duplicate page", DuplicateCurrentPage));
        menu.Items.Add(MenuAction("Rename page…", RenameCurrentPage));

        MenuItem up = MenuAction("Move page up", () => MoveCurrentPage(-1));
        up.IsEnabled = _pageIndex > 0;
        if (!up.IsEnabled) ToolTipService.SetToolTip(up, "This is the first page");
        menu.Items.Add(up);

        MenuItem down = MenuAction("Move page down", () => MoveCurrentPage(1));
        down.IsEnabled = _pageIndex < _notebook.Pages.Count - 1;
        if (!down.IsEnabled) ToolTipService.SetToolTip(down, "This is the last page");
        menu.Items.Add(down);

        menu.Items.Add(new Separator());
        menu.Items.Add(MenuAction("Export page as PNG…", SavePng));

        MenuItem delete = MenuAction("Delete page", DeleteCurrentPage, danger: true);
        delete.IsEnabled = _notebook.Pages.Count > 1;
        if (!delete.IsEnabled)
        {
            delete.ClearValue(ForegroundProperty);
            ToolTipService.SetToolTip(delete, "A notebook must keep at least one page");
        }
        menu.Items.Add(delete);

        menu.IsOpen = true;
    }

    private void DuplicateCurrentPage()
    {
        if (_notebook is null) return;
        FlushSave();

        DocPage page = _notebook.Pages[_pageIndex];
        DocPage? copy = _store.DuplicatePage(page.Id);
        if (copy is null) return;

        Notebook? reloaded = _store.LoadNotebook(_notebook.Id);
        if (reloaded is null) return;
        _notebook = reloaded;

        int index = _notebook.Pages.FindIndex(p => p.Id == copy.Id);
        _pageIndex = index >= 0 ? index : Math.Min(_pageIndex + 1, _notebook.Pages.Count - 1);
        LoadCurrentPage();
    }

    private void RenameCurrentPage()
    {
        if (_notebook is null) return;
        DocPage page = _notebook.Pages[_pageIndex];

        string? title = Dialogs.AskText(this, "Rename page", "Page title", page.Title, "Rename");
        if (title is null) return;

        page.Title = title;
        _store.RenamePage(page.Id, title);
        UpdateTitle();
    }

    private void MoveCurrentPage(int delta)
    {
        if (_notebook is null) return;
        int target = _pageIndex + delta;
        if (target < 0 || target >= _notebook.Pages.Count) return;

        FlushSave();
        DocPage page = _notebook.Pages[_pageIndex];
        _store.MovePage(page.Id, target);

        _notebook.Pages.RemoveAt(_pageIndex);
        _notebook.Pages.Insert(target, page);
        _pageIndex = target;
        UpdateTitle();
    }

    private void DeleteCurrentPage()
    {
        if (_notebook is null) return;
        if (_notebook.Pages.Count <= 1)
        {
            Dialogs.Info(this, "A notebook must keep at least one page.", "Delete page");
            return;
        }

        if (!Dialogs.Confirm(this, "Delete this page? Its ink will be permanently removed.",
                "Delete page", danger: true, okText: "Delete page"))
            return;

        DocPage page = _notebook.Pages[_pageIndex];
        _store.DeletePage(page.Id);
        _notebook.Pages.RemoveAt(_pageIndex);
        if (_pageIndex >= _notebook.Pages.Count) _pageIndex = _notebook.Pages.Count - 1;
        LoadCurrentPage();
    }

    private void Undo_Click(object sender, RoutedEventArgs e)
    {
        if (Surface.Undo.Undo()) _dirty = true;
    }

    private void Redo_Click(object sender, RoutedEventArgs e)
    {
        if (Surface.Undo.Redo()) _dirty = true;
    }

    private void Clear_Click(object sender, RoutedEventArgs e)
    {
        if (Surface.Strokes.Count == 0) return;
        if (!Dialogs.Confirm(this, "Clear all ink from this page?", "Clear page",
                danger: true, okText: "Clear page")) return;
        Surface.ClearPage();
        _dirty = true;
    }

    // ═════════════════════════════════════════════════════════════════════════
    // Export, backup and data folder
    // ═════════════════════════════════════════════════════════════════════════

    private void SavePng()
    {
        var dialog = new SaveFileDialog
        {
            Filter = "PNG image|*.png",
            FileName = "inkflow-page.png",
        };
        if (dialog.ShowDialog(this) != true) return;

        try
        {
            ExportPng(dialog.FileName);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Dialogs.Info(this, "Could not save the image.\n" + ex.Message, "Export failed");
        }
    }

    private void ExportPng(string path)
    {
        const double scale = 2.0;
        int width = Math.Max(1, (int)Math.Ceiling(Surface.ActualWidth * scale));
        int height = Math.Max(1, (int)Math.Ceiling(Surface.ActualHeight * scale));

        var bitmap = new RenderTargetBitmap(width, height, 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        bitmap.Render(Surface);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using FileStream stream = File.Create(path);
        encoder.Save(stream);
    }

    private void OpenDataFolder_Click(object sender, RoutedEventArgs e)
    {
        string folder = Path.GetDirectoryName(_store.DatabasePath) ?? "";
        try
        {
            Directory.CreateDirectory(folder);
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"\"{folder}\"",
                UseShellExecute = true,
            });
        }
        catch (Exception ex) when (ex is Win32Exception or IOException)
        {
            Dialogs.Info(this, "Could not open the data folder.\n" + ex.Message, "Open folder");
        }
    }

    private void Backup_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Filter = "InkFlow library backup (*.db)|*.db|All files (*.*)|*.*",
            FileName = $"inkflow-backup-{DateTime.Now:yyyy-MM-dd-HHmm}.db",
            InitialDirectory = Path.GetDirectoryName(_store.DatabasePath) ?? "",
        };
        if (dialog.ShowDialog(this) != true) return;

        try
        {
            _store.BackupTo(dialog.FileName);
            Dialogs.Info(this, "Backup saved to:\n" + dialog.FileName, "Backup complete");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
                                   or Microsoft.Data.Sqlite.SqliteException)
        {
            Dialogs.Info(this, "Could not create the backup.\n" + ex.Message, "Backup failed");
        }
    }

    private void MigrateDraftIfNeeded()
    {
        try
        {
            string path = DraftStore.DefaultDraftPath();
            if (!File.Exists(path)) return;

            List<Stroke>? strokes = DraftStore.TryLoadStrokes(path);
            if (strokes is null || strokes.Count == 0) return;

            // Only migrate on the very first run of the notebook library.
            if (_store.ListNotebooks().Count > 0 || _store.ListTrash().Count > 0) return;

            Notebook notebook = _store.CreateNotebook("Imported Notes");
            DocPage page = notebook.Pages[0];
            page.Strokes = strokes;
            _store.SavePage(page, notebook.Id);
            // The draft file is deliberately kept as a backup.
        }
        catch (Exception ex) when (ex is IOException or Microsoft.Data.Sqlite.SqliteException)
        {
            // Never block startup because of an old draft.
        }
    }

    // ═════════════════════════════════════════════════════════════════════════
    // Keyboard
    // ═════════════════════════════════════════════════════════════════════════

    private void Window_KeyDown(object sender, KeyEventArgs e)
    {
        bool ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
        bool typing = Keyboard.FocusedElement is TextBox or PasswordBox or ComboBox;

        if (ctrl && e.Key == Key.F)
        {
            ShowLibraryView();
            SearchBox.Focus();
            SearchBox.SelectAll();
            e.Handled = true;
            return;
        }

        if (e.Key == Key.F11)
        {
            ToggleFullScreen();
            e.Handled = true;
            return;
        }

        if (ctrl && !typing && WorkspaceGrid.Visibility == Visibility.Visible)
        {
            if (e.Key == Key.D0 || e.Key == Key.NumPad0) { SetZoom(ZoomMode.BestFit); e.Handled = true; return; }
            if (e.Key == Key.D1 || e.Key == Key.NumPad1) { SetZoom(ZoomMode.Actual); e.Handled = true; return; }
            if (e.Key == Key.OemPlus || e.Key == Key.Add) { StepZoom(1.25); e.Handled = true; return; }
            if (e.Key == Key.OemMinus || e.Key == Key.Subtract) { StepZoom(1 / 1.25); e.Handled = true; return; }
        }

        if (ctrl && e.Key == Key.D)
        {
            if (_diagnostics is null)
            {
                _diagnostics = new DiagnosticsWindow(_input, _settings);
                _diagnostics.Closed += (_, _) => _diagnostics = null;
                _diagnostics.Show();
            }
            else
            {
                _diagnostics.Activate();
            }
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Escape)
        {
            if (_isFullScreen)
                ToggleFullScreen();
            else if (WorkspaceGrid.Visibility == Visibility.Visible || _settingsVisible)
                ShowLibraryView();
            else if (SearchBox.IsKeyboardFocusWithin && SearchBox.Text.Length > 0)
                SearchBox.Clear();
            e.Handled = true;
            return;
        }

        if (ctrl && e.Key == Key.L)
        {
            ShowLibraryView();
            e.Handled = true;
            return;
        }

        if (ctrl && e.Key == Key.O)
        {
            ShowLibraryView();
            CreateNotebook_Click(sender, e);
            e.Handled = true;
            return;
        }

        if (typing) return;
        if (WorkspaceGrid.Visibility != Visibility.Visible) return;

        if (ctrl && e.Key == Key.Z) { Undo_Click(sender, e); e.Handled = true; }
        else if (ctrl && e.Key == Key.Y) { Redo_Click(sender, e); e.Handled = true; }
        else if (ctrl && e.Key == Key.N) { NewPage(); e.Handled = true; }
        else if (ctrl && e.Key == Key.S) { SavePng(); e.Handled = true; }
        else if (e.Key == Key.P) { SetTool(ToolMode.Draw); e.Handled = true; }
        else if (e.Key == Key.E) { Eraser_Click(sender, e); e.Handled = true; }
        else if (e.Key == Key.PageDown) { SwitchPage(_pageIndex + 1); e.Handled = true; }
        else if (e.Key == Key.PageUp) { SwitchPage(_pageIndex - 1); e.Handled = true; }
    }

    // ═════════════════════════════════════════════════════════════════════════
    // Window chrome
    // ═════════════════════════════════════════════════════════════════════════

    private void Minimize_Click(object sender, RoutedEventArgs e) =>
        SystemCommands.MinimizeWindow(this);

    private void Maximize_Click(object sender, RoutedEventArgs e)
    {
        _snapLayout?.Hide();
        ToggleMaximize();
    }

    private void MaximizeButton_MouseEnter(object sender, MouseEventArgs e) => _snapLayout?.Show();

    private void MaximizeButton_MouseLeave(object sender, MouseEventArgs e) => _snapLayout?.ScheduleHide();

    private void Close_Click(object sender, RoutedEventArgs e) =>
        SystemCommands.CloseWindow(this);

    private void ToggleMaximize()
    {
        if (WindowState == WindowState.Maximized)
            SystemCommands.RestoreWindow(this);
        else
            SystemCommands.MaximizeWindow(this);
    }

    private void Window_StateChanged(object sender, EventArgs e)
    {
        if (MaximizeIcon is null) return;
        bool maximized = WindowState == WindowState.Maximized;

        // Maximize/restore glyph, tooltip and accessible name mirror Windows.
        MaximizeIcon.Data = (Geometry)FindResource(maximized ? "IcoRestore" : "IcoMaximize");
        if (MaximizeButton is not null)
        {
            MaximizeButton.ToolTip = maximized ? "Restore down" : "Maximize";
            System.Windows.Automation.AutomationProperties.SetName(
                MaximizeButton, maximized ? "Restore" : "Maximize");
        }

    }

    private void ToggleFullScreen()
    {
        _isFullScreen = !_isFullScreen;
        if (_isFullScreen)
        {
            _preFullScreenState = WindowState;
            TitleBarRow.Height = new GridLength(0);
            LibrarySidebar.Margin = new Thickness(0);
            WindowState = WindowState.Maximized;
        }
        else
        {
            TitleBarRow.Height = new GridLength(34);
            LibrarySidebar.Margin = new Thickness(0, -34, 0, 0);
            WindowState = _preFullScreenState == WindowState.Maximized
                ? WindowState.Maximized
                : WindowState.Normal;
        }
    }

    private static T? FindAncestor<T>(DependencyObject? node) where T : DependencyObject
    {
        while (node is not null and not T)
            node = VisualTreeHelper.GetParent(node);
        return node as T;
    }

    // ═════════════════════════════════════════════════════════════════════════
    // Small helpers
    // ═════════════════════════════════════════════════════════════════════════

    private static string Plural(int count, string one, string many) => count == 1 ? one : many;

    private static double ClampThickness(double value) =>
        double.IsFinite(value) ? Math.Clamp(value, 1, 24) : 3;

    private double HighlighterThickness() => Math.Clamp(ClampThickness(_appSettings.DefaultPenThickness) * 4, 12, 28);

    private PageTemplate DefaultTemplate() =>
        Enum.TryParse(_appSettings.DefaultPageTemplate, true, out PageTemplate template)
            ? template
            : PageTemplate.Ruled;

    private PageSize DefaultPageSize() =>
        string.Equals(_appSettings.DefaultPageSize, "A4", StringComparison.OrdinalIgnoreCase)
            ? PageSize.A4
            : PageSize.Letter;

    private RgbaColor PenColour() => ParseColour(_appSettings.DefaultPenColor, new RgbaColor(25, 25, 30, 255));

    private RgbaColor HighlighterColour() =>
        ParseColour(_appSettings.DefaultHighlighterColor, new RgbaColor(255, 213, 79, 255));

    private static RgbaColor ParseColour(string? hex, RgbaColor fallback)
    {
        if (string.IsNullOrWhiteSpace(hex)) return fallback;
        try
        {
            if (ColorConverter.ConvertFromString(hex) is Color color)
                return new RgbaColor(color.R, color.G, color.B, color.A);
        }
        catch (Exception ex) when (ex is FormatException or NotSupportedException)
        {
        }
        return fallback;
    }

    private static Color HexColour(string hex) => (Color)ColorConverter.ConvertFromString(hex);

    private static SolidColorBrush BrushFromHex(string hex)
    {
        var brush = new SolidColorBrush(HexColour(hex));
        brush.Freeze();
        return brush;
    }

    private static string BrushName(BrushKind kind) => kind switch
    {
        BrushKind.FineTip => "Fine tip",
        BrushKind.Ballpoint => "Ballpoint",
        BrushKind.Fountain => "Fountain",
        BrushKind.Pencil => "Pencil",
        BrushKind.Highlighter => "Highlighter",
        BrushKind.BrushPen => "Brush pen",
        BrushKind.Marker => "Marker",
        _ => kind.ToString(),
    };

    private static string Humanize(DateTimeOffset when)
    {
        TimeSpan delta = DateTimeOffset.UtcNow - when;
        if (delta < TimeSpan.Zero) delta = TimeSpan.Zero;

        if (delta.TotalMinutes < 1) return "just now";
        if (delta.TotalMinutes < 60) return $"{(int)delta.TotalMinutes} min ago";
        if (delta.TotalHours < 24) return $"{(int)delta.TotalHours} hr ago";
        if (delta.TotalDays < 7) return $"{(int)delta.TotalDays} d ago";
        if (delta.TotalDays < 365) return when.ToLocalTime().ToString("MMM d");
        return when.ToLocalTime().ToString("MMM d, yyyy");
    }

    private static string FormatBytes(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        double kb = bytes / 1024.0;
        if (kb < 1024) return $"{kb:0.#} KB";
        double mb = kb / 1024.0;
        if (mb < 1024) return $"{mb:0.#} MB";
        return $"{mb / 1024.0:0.##} GB";
    }
}

/// <summary>View model for one notebook card in the library grid.</summary>
public sealed class NotebookCard
{
    public Guid Id { get; init; }
    public string Title { get; init; } = "";
    public string PageCountText { get; init; } = "";
    public Brush CoverBrush { get; init; } = Brushes.SteelBlue;
    public bool Favorite { get; init; }
    public string FolderLabel { get; init; } = "";
    public bool HasFolder => FolderLabel.Length > 0;
    public string ActivityText { get; init; } = "";
}

/// <summary>View model for a folder chip inside the Folders view.</summary>
public sealed class FolderChipInfo
{
    public string Path { get; init; } = "";
    public string Name { get; init; } = "";
    public string Tooltip { get; init; } = "";
    public string CountText { get; init; } = "";
}
