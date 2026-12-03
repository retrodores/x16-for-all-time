using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Themes.Fluent;

namespace CommanderX16;

internal sealed class PreviewApp : Application
{
    [STAThread]
    private static int Main(string[] args) =>
        AppBuilder.Configure<PreviewApp>().UsePlatformDetect().StartWithClassicDesktopLifetime(args);

    public override void Initialize() => Styles.Add(new FluentTheme());

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var args = desktop.Args ?? Array.Empty<string>();
            var window = new RunOnceWindow(args.Length == 4 && args[0] == "--smoke-test" ? args[1] : null);
            desktop.MainWindow = window;
            if (args.Length == 4 && args[0] == "--smoke-test")
                window.Opened += async (_, _) => desktop.Shutdown(await window.SmokeTest(args[2], args[3]));
        }
        base.OnFrameworkInitializationCompleted();
    }
}
