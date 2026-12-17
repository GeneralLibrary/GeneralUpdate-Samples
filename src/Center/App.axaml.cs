using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Center.ViewModels;

namespace Center;

public sealed partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime lifetime)
        {
            var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "GeneralUpdate-Samples", "settings.json");
            lifetime.MainWindow = new MainWindow { DataContext = new ShellViewModel(path) };
        }
        base.OnFrameworkInitializationCompleted();
    }
}
