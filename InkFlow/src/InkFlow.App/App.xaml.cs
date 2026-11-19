using System.IO;
using System.Windows;

namespace InkFlow.App;

public partial class App : Application
{
    public App()
    {
        DispatcherUnhandledException += (_, e) =>
        {
            Log(e.Exception);
            MessageBox.Show(
                "InkFlow hit an unexpected error and could not finish that action.\n\n" +
                e.Exception.Message + "\n\nDetails were written to:\n" + LogPath(),
                "InkFlow", MessageBoxButton.OK, MessageBoxImage.Error);
            e.Handled = true;
        };
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Log(e.ExceptionObject as Exception);
    }

    private static string LogPath() => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "InkFlow", "crash.log");

    private static void Log(Exception? exception)
    {
        if (exception is null) return;
        try
        {
            string path = LogPath();
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.AppendAllText(path,
                $"{DateTimeOffset.Now:O}\n{exception}\n\n");
        }
        catch (IOException)
        {
        }
    }
}
