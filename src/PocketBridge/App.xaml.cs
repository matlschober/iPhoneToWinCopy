using System.Windows;
using System.Threading;
using System.IO;

namespace PocketBridge;

public partial class App : Application
{
    private Mutex? _instance;

    internal static void ApplyUiLanguage(string preference)
    {
        UiText.SetDesktopLanguage(preference);
        if (Current is not { } app) return;
        foreach (var resource in UiText.Desktop.Resources()) app.Resources[resource.Key] = resource.Value;
    }

    internal static void ApplyAppearance(string appearance)
    {
        if (Current is not { } app) return;
#pragma warning disable WPF0001
        app.ThemeMode = appearance switch
        {
            "light" => ThemeMode.Light,
            "dark" => ThemeMode.Dark,
            _ => ThemeMode.System
        };
#pragma warning restore WPF0001
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        ApplyUiLanguage(UiText.Automatic);
        _instance = new Mutex(true, @"Local\PocketBridge", out var created);
        if (!created)
        {
            MessageBox.Show(UiText.T("AlreadyRunning"), "PocketBridge");
            Shutdown();
            return;
        }
        base.OnStartup(e);
        try
        {
            MainWindow = new MainWindow();
            MainWindow.Show();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(UiText.T("CacheUnavailable") + "\n\n" + ex.Message, "PocketBridge", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }
    protected override void OnExit(ExitEventArgs e)
    {
        _instance?.Dispose();
        base.OnExit(e);
    }
}
