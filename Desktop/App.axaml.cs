using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;

namespace Npp;

public sealed partial class App : Application
{
    internal static ApiClient? Api { get; set; }
    internal static string? StartupError { get; set; }

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = Api is { } api
                ? new MainWindow(api)
                : Dialogs.Message("Не удалось запустить REST API", StartupError ?? "", WindowStartupLocation.CenterScreen);
        }
        base.OnFrameworkInitializationCompleted();
    }
}
