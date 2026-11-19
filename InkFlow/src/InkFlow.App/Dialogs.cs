using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace InkFlow.App;

/// <summary>Small, themed modal dialogs used by the library (rename, move, create).</summary>
internal static class Dialogs
{
    public static string? AskText(Window owner, string title, string label, string initial,
                                  string okText = "Save", string? hint = null)
    {
        Window dialog = CreateWindow(owner, title, 400);
        var root = new StackPanel { Margin = new Thickness(20) };

        root.Children.Add(new TextBlock
        {
            Text = label,
            FontSize = 12,
            Foreground = Brush(owner, "TextMutedBrush"),
            Margin = new Thickness(0, 0, 0, 6),
        });

        var box = new TextBox { Text = initial, MinWidth = 320 };
        root.Children.Add(box);

        if (hint is not null)
        {
            root.Children.Add(new TextBlock
            {
                Text = hint,
                FontSize = 11,
                Foreground = Brush(owner, "TextMutedBrush"),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 7, 0, 0),
            });
        }

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 18, 0, 0),
        };
        var cancel = new Button
        {
            Content = "Cancel",
            Style = (Style)owner.FindResource("SecondaryButton"),
            IsCancel = true,
            Margin = new Thickness(0, 0, 8, 0),
        };
        var ok = new Button
        {
            Content = okText,
            Style = (Style)owner.FindResource("PrimaryButton"),
            IsDefault = true,
        };
        buttons.Children.Add(cancel);
        buttons.Children.Add(ok);
        root.Children.Add(buttons);

        bool accepted = false;
        ok.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(box.Text)) return;
            accepted = true;
            dialog.Close();
        };

        dialog.Content = root;
        dialog.Loaded += (_, _) => { box.Focus(); box.SelectAll(); };
        dialog.ShowDialog();
        return accepted ? box.Text.Trim() : null;
    }

    public static string? Choose(Window owner, string title, string label, IReadOnlyList<string> options,
                                 string? selected = null, string okText = "Choose")
    {
        Window dialog = CreateWindow(owner, title, 400);
        var root = new StackPanel { Margin = new Thickness(20) };

        root.Children.Add(new TextBlock
        {
            Text = label,
            FontSize = 12,
            Foreground = Brush(owner, "TextMutedBrush"),
            Margin = new Thickness(0, 0, 0, 8),
        });

        var list = new ListBox
        {
            ItemsSource = options,
            Height = 230,
            Background = Brush(owner, "SurfaceBrush"),
            Foreground = Brush(owner, "TextBrush"),
            BorderBrush = Brush(owner, "BorderBrush"),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(4),
            Cursor = Cursors.Hand,
        };
        if (selected is not null && options.Contains(selected)) list.SelectedItem = selected;
        else if (options.Count > 0) list.SelectedIndex = 0;
        root.Children.Add(list);

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 18, 0, 0),
        };
        var cancel = new Button
        {
            Content = "Cancel",
            Style = (Style)owner.FindResource("SecondaryButton"),
            IsCancel = true,
            Margin = new Thickness(0, 0, 8, 0),
        };
        var ok = new Button
        {
            Content = okText,
            Style = (Style)owner.FindResource("PrimaryButton"),
            IsDefault = true,
        };
        buttons.Children.Add(cancel);
        buttons.Children.Add(ok);
        root.Children.Add(buttons);

        bool accepted = false;
        ok.Click += (_, _) =>
        {
            if (list.SelectedItem is not string value) return;
            accepted = true;
            dialog.Close();
        };
        list.MouseDoubleClick += (_, _) => ok.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

        dialog.Content = root;
        dialog.ShowDialog();
        return accepted && list.SelectedItem is string chosen ? chosen : null;
    }

    /// <summary>Themed confirmation dialog. <paramref name="danger"/> uses the destructive style.</summary>
    public static bool Confirm(Window owner, string message, string title, bool danger = false,
                               string? okText = null)
    {
        Window dialog = CreateWindow(owner, title, 440);
        var root = new StackPanel { Margin = new Thickness(22) };

        root.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 15,
            FontWeight = FontWeights.SemiBold,
            Foreground = Brush(owner, "TextBrush"),
        });
        root.Children.Add(new TextBlock
        {
            Text = message,
            TextWrapping = TextWrapping.Wrap,
            FontSize = 12.5,
            LineHeight = 19,
            Foreground = Brush(owner, "TextMutedBrush"),
            Margin = new Thickness(0, 9, 0, 0),
        });

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 20, 0, 0),
        };
        var cancel = new Button
        {
            Content = "Cancel",
            Style = (Style)owner.FindResource("SecondaryButton"),
            IsCancel = true,
            MinWidth = 88,
            Margin = new Thickness(0, 0, 8, 0),
        };
        var ok = new Button
        {
            Content = okText ?? (danger ? "Delete" : "Continue"),
            Style = (Style)owner.FindResource(danger ? "DangerButton" : "PrimaryButton"),
            IsDefault = true,
            MinWidth = 88,
        };
        buttons.Children.Add(cancel);
        buttons.Children.Add(ok);
        root.Children.Add(buttons);

        bool accepted = false;
        ok.Click += (_, _) => { accepted = true; dialog.Close(); };

        dialog.Content = root;
        dialog.ShowDialog();
        return accepted;
    }

    /// <summary>Themed single-button information dialog.</summary>
    public static void Info(Window owner, string message, string title)
    {
        Window dialog = CreateWindow(owner, title, 420);
        var root = new StackPanel { Margin = new Thickness(22) };

        root.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 15,
            FontWeight = FontWeights.SemiBold,
            Foreground = Brush(owner, "TextBrush"),
        });
        root.Children.Add(new TextBlock
        {
            Text = message,
            TextWrapping = TextWrapping.Wrap,
            FontSize = 12.5,
            LineHeight = 19,
            Foreground = Brush(owner, "TextMutedBrush"),
            Margin = new Thickness(0, 9, 0, 0),
        });

        var ok = new Button
        {
            Content = "OK",
            Style = (Style)owner.FindResource("PrimaryButton"),
            IsDefault = true,
            IsCancel = true,
            MinWidth = 88,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 20, 0, 0),
        };
        ok.Click += (_, _) => dialog.Close();
        root.Children.Add(ok);

        dialog.Content = root;
        dialog.ShowDialog();
    }

    private static Window CreateWindow(Window owner, string title, double width)
    {
        var dialog = new Window
        {
            Title = title,
            Owner = owner,
            Width = width,
            SizeToContent = SizeToContent.Height,
            ResizeMode = ResizeMode.NoResize,
            ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = Brush(owner, "BgBrush"),
            Foreground = Brush(owner, "TextBrush"),
            FontFamily = owner.FontFamily,
        };
        dialog.SourceInitialized += (_, _) => ApplyDarkTitleBar(dialog);
        return dialog;
    }

    private static void ApplyDarkTitleBar(Window window)
    {
        if (!ThemeManager.IsDark) return;
        IntPtr handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero) return;

        int enabled = 1;
        // 20 = DWMWA_USE_IMMERSIVE_DARK_MODE (Win10 2004+), 19 on older builds.
        if (DwmSetWindowAttribute(handle, 20, ref enabled, sizeof(int)) != 0)
            DwmSetWindowAttribute(handle, 19, ref enabled, sizeof(int));
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    private static Brush Brush(Window owner, string key) => (Brush)owner.FindResource(key);
}
