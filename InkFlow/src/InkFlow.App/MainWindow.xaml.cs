using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using InkFlow.Core;
using InkFlow.Core.Serialization;
using InkFlow.Documents;
using InkFlow.Documents.Serialization;
using InkFlow.Input;
using InkFlow.Rendering;
using InkFlow.Storage;
using Microsoft.Win32;

namespace InkFlow.App;

public partial class MainWindow : Window
{
    private readonly InputSettings _settings = new();
    private readonly StylusInputSource _input;
    private readonly DiagnosticsCollector _diag = new();
    private readonly DispatcherTimer _statusTimer = new();
    private readonly List<ActiveBrush> _brushes;
    private int _brushIndex;
    private bool _dirty;
    private ActiveBrush _brush = new();
    private void RenameNotebook_Click(object sender, RoutedEventArgs e)
    {
        NotebookCard? card = null;
        if (sender is MenuItem mi && mi.Parent is ContextMenu cm && cm.PlacementTarget is FrameworkElement fe && fe.DataContext is NotebookCard c) card = c;
        if (card is null) return;
        string title = card.Title;
        var dlg = new Window { Title = "Rename", Width = 320, Height = 140, WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = this, Background = (Brush)FindResource("ChromeBg") };
        var panel = new StackPanel { Margin = new Thickness(16) };
        var tb = new TextBox { Text = title, Margin = new Thickness(0, 0, 0, 12) };
        var ok = new Button { Content = "Rename", Width = 80, HorizontalAlignment = HorizontalAlignment.Right, IsDefault = true };
        ok.Click += (_, _) => { title = tb.Text; dlg.Close(); };
        tb.KeyDown += (_, ev) => { if (ev.Key == Key.Enter) { title = tb.Text; dlg.Close(); ev.Handled = true; } };
        panel.Children.Add(new TextBlock { Text = "New title", Foreground = (Brush)FindResource("TextFg"), Margin = new Thickness(0, 0, 0, 4) });
        panel.Children.Add(tb);
        panel.Children.Add(ok);
        dlg.Content = panel;
        dlg.ShowDialog();
        if (string.IsNullOrWhiteSpace(title)) return;
        _store.RenameNotebook(card.Id, title.Trim());
        RefreshLibrary();
    }

    private void ToggleFavorite_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem mi && mi.Parent is ContextMenu cm && cm.PlacementTarget is FrameworkElement fe && fe.DataContext is NotebookCard card)
        {
            var nb = _store.LoadNotebook(card.Id);
            if (nb is null) return;
            _store.SetNotebookFavorite(card.Id, !nb.Favorite);
            RefreshLibrary();
        }
    }

    private void DeleteNotebook_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem mi && mi.Parent is ContextMenu cm && cm.PlacementTarget is FrameworkElement fe && fe.DataContext is NotebookCard card)
        {
            if (MessageBox.Show(this, $"Delete notebook \"{card.Title}\"?", "InkFlow",
                    MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
            _store.DeleteNotebook(card.Id);
            RefreshLibrary();
        }
    }
    private void OpenNotebook(Guid id)
    {
        _notebook = _store.LoadNotebook(id);
        if (_notebook is null || _notebook.Pages.Count == 0)
        {
            _notebook = _store.CreateNotebook("My First Notebook");
        }
        _pageIndex = 0;
        if (TemplateCombo != null)
        {
            TemplateCombo.ItemsSource = Enum.GetValues(typeof(PageTemplate));
            TemplateCombo.SelectedItem = _notebook.Pages[0].Template;
        }
        LoadCurrentPage();
        ShowWorkspace();
    }

    private void NotebookCard_Click(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.DataContext is NotebookCard card)
        {
            OpenNotebook(card.Id);
        }
    }

    private void CreateNotebook_Click(object sender, RoutedEventArgs e)
    {
        string title = "Untitled notebook";
        var dlg = new Window
        {
            Title = "New notebook",
            Width = 360, Height = 160,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner = this,
            Background = (Brush)FindResource("ChromeBg"),
        };
        var panel = new StackPanel { Margin = new Thickness(16) };
        var tb = new TextBox { Text = title, Margin = new Thickness(0, 0, 0, 12) };
        var ok = new Button { Content = "Create", Width = 80, HorizontalAlignment = HorizontalAlignment.Right, IsDefault = true };
        ok.Click += (_, _) => { title = tb.Text; dlg.Close(); };
        panel.Children.Add(new TextBlock { Text = "Notebook title", Foreground = (Brush)FindResource("TextFg"), Margin = new Thickness(0, 0, 0, 4) });
        panel.Children.Add(tb);
        panel.Children.Add(ok);
        tb.KeyDown += (_, e) => { if (e.Key == Key.Enter) { title = tb.Text; dlg.Close(); e.Handled = true; } };
        dlg.Content = panel;
        dlg.ShowDialog();
        if (string.IsNullOrWhiteSpace(title)) title = "Untitled notebook";

        var nb = _store.CreateNotebook(title);
        OpenNotebook(nb.Id);
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e) => RefreshLibrary();

    private void Library_Click(object sender, RoutedEventArgs e)
    {
        if (_notebook is not null) SaveCurrentPage(force: true);
        _notebook = null;
        ShowLibrary();
    }

    private void NavAll_Click(object sender, RoutedEventArgs e) { _libraryFilter = "All"; UpdateNavActive(); RefreshLibrary(); }
    private void NavRecent_Click(object sender, RoutedEventArgs e) { _libraryFilter = "Recent"; UpdateNavActive(); RefreshLibrary(); }
    private void NavFavorites_Click(object sender, RoutedEventArgs e) { _libraryFilter = "Favorites"; UpdateNavActive(); RefreshLibrary(); }
    private void NavFolders_Click(object sender, RoutedEventArgs e) { _libraryFilter = "Folders"; UpdateNavActive(); RefreshLibrary(); }
    private void NavTrash_Click(object sender, RoutedEventArgs e) { _libraryFilter = "Trash"; UpdateNavActive(); RefreshLibrary(); }

    private void UpdateNavActive()
    {
        var map = new Dictionary<string, Button>
        {
            ["All"] = NavAllBtn, ["Recent"] = NavRecentBtn, ["Favorites"] = NavFavoritesBtn,
            ["Folders"] = NavFoldersBtn, ["Trash"] = NavTrashBtn,
        };
        foreach (var kv in map)
        {
            kv.Value.Style = kv.Key == _libraryFilter
                ? (Style)FindResource("NavItemActive") : (Style)FindResource("NavItem");
        }
    }
    private void NavSettings_Click(object sender, RoutedEventArgs e)
    {
        MessageBox.Show(this, "Settings coming soon.", "InkFlow", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    // Phase 2: notebook storage
    private readonly NotebookStore _store;
    private Notebook? _notebook;
    private int _pageIndex;
    private bool _loadingPage;
    private string _libraryFilter = "All";

    public MainWindow()
    {
        InitializeComponent();

        // Pen taps on toolbar controls must feel instant: disable press-and-hold,
        // flicks, and tap/touch feedback (these add latency to Click events).
        Stylus.SetIsPressAndHoldEnabled(this, false);
        Stylus.SetIsFlicksEnabled(this, false);
        Stylus.SetIsTapFeedbackEnabled(this, false);
        Stylus.SetIsTouchFeedbackEnabled(this, false);

        _brushes = BrushCatalog.Defaults().ToList();
        _brush.Kind = _brushes[0].Kind; _brush.Color = _brushes[0].Color; _brush.Thickness = _brushes[0].Thickness; _brush.Opacity = _brushes[0].Opacity;
        Surface.SetBrush(_brush);
        Surface.SetSettings(_settings);

        _input = new StylusInputSource(Surface, _settings);
        _input.Down += Surface.OnDown;
        _input.Move += Surface.OnMove;
        _input.Up += Surface.OnUp;

        // Content changes (stroke added, erase, undo/redo, clear) trigger instant save.
        Surface.Undo.Changed += OnContentChanged;

        // Diagnostics taps: subscribed after the surface handlers so they never run first.
        _input.Down += p => _diag.HandlePacket(p);
        _input.Move += p => _diag.HandlePacket(p);
        _input.Up += p => _diag.HandlePacket(p);

        Surface.Undo.Changed += OnContentChanged;

        // Instant persistence: any content change saves within 300 ms.
        _saveDebounce.Interval = TimeSpan.FromMilliseconds(300);
        _saveDebounce.Tick += (_, _) => { _saveDebounce.Stop(); Autosave(); };

        _statusTimer.Interval = TimeSpan.FromMilliseconds(250);
        _statusTimer.Tick += (_, _) => RefreshStatus();
        _statusTimer.Start();

        // Phase 2: open the notebook library and load (or create) the active notebook.
        _store = NotebookStore.Open(NotebookStore.DefaultLibraryPath());
        Loaded += (_, _) => InitializeNotebook();

        UpdateStatus();
    }

    private readonly DispatcherTimer _saveDebounce = new();

    private void OnContentChanged()
    {
        if (_loadingPage) return;
        _dirty = true;
        UpdateStatus();
        _saveDebounce.Stop();
        _saveDebounce.Start();
    }

    private void InitializeNotebook()
    {
        MigrateDraftIfNeeded();
        RefreshLibrary();
        ShowLibrary();
    }

    private void ShowLibrary()
    {
        WorkspaceGrid.Visibility = Visibility.Collapsed;
        LibraryGrid.Visibility = Visibility.Visible;
        Title = "InkFlow — Library";
        RefreshLibrary();
    }

    private void ShowWorkspace()
    {
        LibraryGrid.Visibility = Visibility.Collapsed;
        WorkspaceGrid.Visibility = Visibility.Visible;
    }

    private void RefreshLibrary()
    {
        if (NotebookList is null) return;
        var search = SearchBox?.Text?.Trim() ?? "";
        var summaries = _store.ListNotebooks();
        // filter
        IEnumerable<NotebookSummary> filtered = summaries;
        if (_libraryFilter == "Favorites") filtered = summaries.Where(s => _store.LoadNotebook(s.Id)?.Favorite == true);
        else if (_libraryFilter == "Recent") filtered = summaries.OrderByDescending(s => s.ModifiedUtc).Take(10);
        else if (_libraryFilter == "Folders") filtered = summaries;
        else if (_libraryFilter == "Trash") filtered = Enumerable.Empty<NotebookSummary>();

        var cards = new List<NotebookCard>();
        foreach (var s in filtered)
        {
            if (!string.IsNullOrEmpty(search) &&
                s.Title.IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0) continue;
            var nb = _store.LoadNotebook(s.Id);
            var coverColors = new[] { "#FF4F7CFF", "#FF9B7BFF", "#FF4FC3A1", "#FFFF9B7B", "#FFFF7B9B", "#FF1B2A4A" };
            var color = coverColors[Math.Abs(s.Id.GetHashCode()) % coverColors.Length];
            cards.Add(new NotebookCard
            {
                Id = s.Id,
                Title = s.Title,
                PageCountText = $"{s.PageCount} page{(s.PageCount == 1 ? "" : "s")}",
                CoverBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color)),
            });
        }
        // favorites first
        cards = cards.OrderBy(c => _store.LoadNotebook(c.Id)?.Favorite == true ? 0 : 1)
                    .ThenBy(c => c.Title).ToList();
        NotebookList.ItemsSource = cards;
        if (EmptyState != null) EmptyState.Visibility = cards.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private static Color ColorFromPacked(RgbaColor c) => Color.FromArgb(c.A, c.R, c.G, c.B);

    private void MigrateDraftIfNeeded()
    {
        try
        {
            string path = DraftStore.DefaultDraftPath();
            if (!File.Exists(path)) return;
            var strokes = DraftStore.TryLoadStrokes(path);
            if (strokes == null || strokes.Count == 0) return;

            // Only migrate if no notebooks exist yet (first run of Phase 2).
            if (_store.ListNotebooks().Count > 0) return;

            var nb = _store.CreateNotebook("Imported Notes");
            var page = nb.Pages[0];
            page.Strokes = strokes;
            _store.SavePage(page, nb.Id);
            // keep the draft file as a backup; don't delete
        }
        catch (IOException) { }
        catch (Exception) { /* never block startup */ }
    }

    private void LoadCurrentPage()
    {
        if (_notebook is null || _pageIndex < 0 || _pageIndex >= _notebook.Pages.Count) return;
        _loadingPage = true;
        Surface.ClearPage();
        var page = _notebook.Pages[_pageIndex];
        Surface.SetTemplate(page.Template);
        Surface.SetPageBackground(page.Background);
        if (page.Strokes.Count > 0)
        {
            Surface.LoadStrokes(StrokeCodec.Encode(page.Strokes));
        }
        Surface.SetBrush(_brush);
        if (TemplateCombo != null) TemplateCombo.SelectedItem = page.Template;
        _loadingPage = false;
        UpdateStatus();
        UpdateTitle();
    }

    private void UpdateTitle()
    {
        if (_notebook is null) { Title = "InkFlow"; return; }
        Title = $"InkFlow — {_notebook.Title} — Page {_pageIndex + 1} of {_notebook.Pages.Count}";
        if (PageLabel != null) PageLabel.Text = $"Page {_pageIndex + 1} of {_notebook.Pages.Count}";
    }

    private void SaveCurrentPage(bool force = false)
    {
        if (_notebook is null) return;
        if (!_dirty && !force) return;
        try
        {
            var page = _notebook.Pages[_pageIndex];
            page.Strokes = new List<Stroke>(Surface.Strokes);
            page.ModifiedUtc = DateTimeOffset.UtcNow;
            byte[] blob = PageCodec.Encode(page);
            _store.SavePageStrokes(page.Id, blob, page.Strokes.Count);
            _dirty = false;
        }
        catch (IOException) { }
        catch (Exception) { /* retry next tick */ }
    }

    private void SwitchPage(int newIndex)
    {
        if (_notebook is null) return;
        if (newIndex < 0 || newIndex >= _notebook.Pages.Count) return;
        if (newIndex == _pageIndex) return;
        SaveCurrentPage(force: true);
        _pageIndex = newIndex;
        LoadCurrentPage();
    }

    private void NewPage()
    {
        if (_notebook is null) return;
        SaveCurrentPage(force: true);
        var page = new InkFlow.Documents.Page { Title = $"Page {_notebook.Pages.Count + 1}" };
        _store.AddPage(_notebook.Id, page);
        _notebook.Pages.Add(page);
        _pageIndex = _notebook.Pages.Count - 1;
        LoadCurrentPage();
    }

    private void DeleteCurrentPage()
    {
        if (_notebook is null || _notebook.Pages.Count <= 1) return;
        if (MessageBox.Show(this, "Delete this page?", "InkFlow",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        var page = _notebook.Pages[_pageIndex];
        _store.DeletePage(page.Id);
        _notebook.Pages.RemoveAt(_pageIndex);
        if (_pageIndex >= _notebook.Pages.Count) _pageIndex = _notebook.Pages.Count - 1;
        LoadCurrentPage();
    }

    // ---------------- toolbar ----------------

    private void SetTool(ToolMode tool)
    {
        Surface.SetTool(tool);
        BtnPen.Style = tool == ToolMode.Draw
            ? (Style)FindResource("ActiveToolButton") : (Style)FindResource("ToolButton");
        BtnEraser.Style = tool == ToolMode.Draw
            ? (Style)FindResource("ToolButton") : (Style)FindResource("ActiveToolButton");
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
        var next = Surface.Tool == ToolMode.EraseStroke ? ToolMode.ErasePixel
                 : Surface.Tool == ToolMode.ErasePixel ? ToolMode.Draw
                 : ToolMode.EraseStroke;
        SetTool(next);
    }

    private Popup? _colorPopup;

    private static readonly RgbaColor[] Palette =
    {
        new(25, 25, 30, 255),    // ink black
        new(20, 60, 160, 255),   // blue
        new(180, 30, 40, 255),   // red
        new(20, 120, 60, 255),   // green
        new(230, 140, 20, 255),  // orange
        new(140, 60, 180, 255),  // purple
        new(0, 0, 0, 0),         // (highlighter yellow handled by brush)
    };

    private void Color_Click(object sender, RoutedEventArgs e)
    {
        if (_colorPopup == null) BuildColorPopup();
        _colorPopup!.IsOpen = true;
    }

    private void BuildColorPopup()
    {
        var panel = new WrapPanel { Width = 150, Margin = new Thickness(10) };
        foreach (var c in Palette.Take(6))
        {
            var swatch = new Border
            {
                Width = 34, Height = 34,
                CornerRadius = new CornerRadius(17),
                Margin = new Thickness(4),
                Cursor = Cursors.Hand,
                Background = new SolidColorBrush(Color.FromArgb(c.A, c.R, c.G, c.B)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(255, 255, 255)),
                BorderThickness = new Thickness(1),
                ToolTip = "Use this color",
            };
            var color = c; // capture
            swatch.MouseLeftButtonUp += (_, _) =>
            {
                _brush.Color = color;
                Surface.SetBrush(_brush);
                UpdateColorSwatch();
                _colorPopup!.IsOpen = false;
                _dirty = true;
            };
            panel.Children.Add(swatch);
        }

        _colorPopup = new Popup
        {
            PlacementTarget = BtnColor,
            Placement = PlacementMode.Bottom,
            StaysOpen = false,
            AllowsTransparency = true,
            Child = new Border
            {
                Background = (Brush)FindResource("ToolbarBg"),
                CornerRadius = new CornerRadius(10),
                BorderBrush = (Brush)FindResource("Accent"),
                BorderThickness = new Thickness(1),
                Child = panel,
            },
        };
        UpdateColorSwatch();
    }

    private void UpdateColorSwatch()
    {
        var c = _brush.Color;
        ColorSwatch.Background = new SolidColorBrush(Color.FromArgb(c.A, c.R, c.G, c.B));
    }

    private void Brush_Click(object sender, RoutedEventArgs e)
    {
        _brushIndex = (_brushIndex + 1) % _brushes.Count;
        var b = _brushes[_brushIndex];
        _brush.Kind = b.Kind; _brush.Color = b.Color; _brush.Thickness = b.Thickness; _brush.Opacity = b.Opacity;
        SizeSlider.Value = b.Thickness;
        Surface.SetBrush(_brush);
        UpdateColorSwatch();
        BtnBrush.Content = b.Kind switch
        {
            BrushKind.FineTip => "Fine tip",
            BrushKind.Ballpoint => "Ballpoint",
            BrushKind.Fountain => "Fountain",
            BrushKind.Pencil => "Pencil",
            BrushKind.Highlighter => "Highlighter",
            _ => b.Kind.ToString(),
        };
        SetTool(ToolMode.Draw);
    }

    private void SizeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!IsLoaded) return;
        _brush.Thickness = SizeSlider.Value;
        Surface.SetBrush(_brush);
    }

    private void PrevPage_Click(object sender, RoutedEventArgs e) => SwitchPage(_pageIndex - 1);
    private void NextPage_Click(object sender, RoutedEventArgs e) => SwitchPage(_pageIndex + 1);
    private void NewPage_Click(object sender, RoutedEventArgs e) => NewPage();

    private void TemplateCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || _notebook is null || _loadingPage) return;
        if (TemplateCombo.SelectedItem is not PageTemplate tpl) return;
        var page = _notebook.Pages[_pageIndex];
        if (page.Template == tpl) return;
        page.Template = tpl;
        Surface.SetTemplate(tpl);
        SaveCurrentPage(force: true);
    }
    private void Undo_Click(object sender, RoutedEventArgs e) { if (Surface.Undo.Undo()) _dirty = true; }
    private void Redo_Click(object sender, RoutedEventArgs e) { if (Surface.Undo.Redo()) _dirty = true; }

    private void Clear_Click(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show(this, "Clear this page?", "InkFlow",
                MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
        {
            Surface.ClearPage();
            _dirty = true;
        }
    }

    // ---------------- keyboard ----------------

    private void Window_KeyDown(object sender, KeyEventArgs e)
    {
        bool ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
        if (ctrl && e.Key == Key.Z) { Undo_Click(sender, e); e.Handled = true; }
        else if (ctrl && e.Key == Key.Y) { Redo_Click(sender, e); e.Handled = true; }
        else if (ctrl && e.Key == Key.N) { NewPage(); e.Handled = true; }
        else if (ctrl && e.Key == Key.O) { CreateNotebook_Click(sender, e); e.Handled = true; }
        else if (ctrl && e.Key == Key.L) { Library_Click(sender, e); e.Handled = true; }
        else if (e.Key == Key.P) SetTool(ToolMode.Draw);
        else if (e.Key == Key.E) Eraser_Click(sender, e);
        else if (e.Key == Key.PageDown) { SwitchPage(_pageIndex + 1); e.Handled = true; }
        else if (e.Key == Key.PageUp) { SwitchPage(_pageIndex - 1); e.Handled = true; }
        else if (ctrl && e.Key == Key.S) { SavePng(); e.Handled = true; }
        else if (e.Key == Key.Escape) Close();
    }

    private void SavePng()
    {
        var dlg = new SaveFileDialog { Filter = "PNG image|*.png", FileName = "inkflow-page.png" };
        if (dlg.ShowDialog(this) != true) return;
        ExportPng(dlg.FileName);
        _dirty = false;
    }

    private void ExportPng(string path)
    {
        int w = (int)Math.Ceiling(Surface.ActualWidth * (VisualTreeHelper.GetDpi(Surface).PixelsPerDip));
        int h = (int)Math.Ceiling(Surface.ActualHeight * (VisualTreeHelper.GetDpi(Surface).PixelsPerDip));
        var rtb = new RenderTargetBitmap(w, h, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
        rtb.Render(Surface);
        var enc = new System.Windows.Media.Imaging.PngBitmapEncoder();
        enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
        using var fs = File.Create(path);
        enc.Save(fs);
    }

    // ---------------- autosave / recovery ----------------

    private void Autosave(bool force = false)
    {
        SaveCurrentPage(force);
    }

    /// <summary>Silently restores the latest draft on launch — no prompt. Clear page for a fresh start.</summary>
    private void AutoRestoreDraft()
    {
        try
        {
            string path = DraftStore.DefaultDraftPath();
            if (!File.Exists(path)) return;
            var strokes = DraftStore.TryLoadStrokes(path);
            if (strokes == null || strokes.Count == 0) return;
            Surface.LoadStrokes(File.ReadAllBytes(path));
            StatusStrokes.Text = $"restored {strokes.Count} strokes";
        }
        catch (IOException) { }
    }

    // ---------------- status / chrome ----------------

    private void RefreshStatus()
    {
        StatusPressure.Text = _diag.PacketCount == 0 ? "pressure: —"
            : $"pressure: {_diag.LastPressure:P0}  ({_diag.LastSource})";
        StatusRate.Text = $"report rate: {( _diag.ReportHz > 0 ? $"{_diag.ReportHz:F0} Hz" : "—")}";
    }

    private void UpdateStatus()
    {
        StatusStrokes.Text = $"strokes: {Surface.Strokes.Count}";
    }

    private void TitleBar_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;
        // Don't drag when clicking the caption buttons (min/max/close).
        if (e.OriginalSource is DependencyObject src && FindAncestor<Button>(src) != null) return;
        DragMove();
    }

    private static T? FindAncestor<T>(DependencyObject? node) where T : DependencyObject
    {
        while (node != null && node is not T)
            node = System.Windows.Media.VisualTreeHelper.GetParent(node);
        return node as T;
    }

    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void Maximize_Click(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    private void Close_Click(object sender, RoutedEventArgs e) { Autosave(force: true); Close(); }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        Autosave(force: true);
        base.OnClosing(e);
    }
}

public sealed class NotebookCard
{
    public Guid Id { get; set; }
    public string Title { get; set; } = "";
    public string PageCountText { get; set; } = "";
    public Brush CoverBrush { get; set; } = Brushes.SteelBlue;
}
