using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Controls;
using Avalonia.Styling;

namespace PocketBridge.Desktop;

public partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    internal static void ApplyUiLanguage(string preference)
    {
        UiText.SetDesktopLanguage(preference);
        if (Current is not { } app) return;
        foreach (var resource in UiText.Desktop.Resources()) app.Resources[resource.Key] = resource.Value;
    }

    internal static void ApplyAppearance(string appearance)
    {
        if (Current is not { } app) return;
        app.RequestedThemeVariant = appearance switch
        {
            "light" => ThemeVariant.Light,
            "dark" => ThemeVariant.Dark,
            _ => ThemeVariant.Default
        };
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            ApplyUiLanguage(UiText.Automatic);
            try
            {
                string? root = null;
                var port = ReceiverServer.Port;
                var arguments = desktop.Args ?? [];
                for (var i = 0; i < arguments.Length; i++)
                {
                    if (arguments[i] == "--data-dir" && i + 1 < arguments.Length) root = arguments[++i];
                    else if (arguments[i] == "--port" && i + 1 < arguments.Length && int.TryParse(arguments[++i], out var value) && value is > 1023 and < 65536) port = value;
                    else throw new ArgumentException(UiText.T("InvalidArgs"));
                }
                desktop.MainWindow = new MainWindow(root, port);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
            {
                var close = new Button { Content = UiText.T("Close") };
                var error = new Window { Title = UiText.T("DesktopStartupTitle"), Width = 540, SizeToContent = SizeToContent.Height, Content = new StackPanel { Margin = new Thickness(25), Spacing = 20, Children = { new TextBlock { Text = UiText.T("DesktopStartupHelp") + "\n\n" + ex.Message, TextWrapping = Avalonia.Media.TextWrapping.Wrap }, close } } };
                close.Click += (_, _) => error.Close(); desktop.MainWindow = error;
            }
        }
        base.OnFrameworkInitializationCompleted();
    }
}
