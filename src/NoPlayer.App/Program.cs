using Avalonia;

namespace NoPlayer.App;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        NoShellIcons.RefreshAfterUpdate("NoPlayer");
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .LogToTrace();
}
