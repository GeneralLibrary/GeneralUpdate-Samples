using Avalonia.Controls;
using Center.ViewModels;
using Ursa.Controls;

namespace Center;

public sealed partial class MainWindow : UrsaWindow
{
    private bool _closing;
    private bool _disposed;

    public MainWindow()
    {
        InitializeComponent();
        Opened += async (_, _) =>
        {
            if (DataContext is ShellViewModel shell) await shell.ToggleServerCommand.ExecuteAsync(null);
        };
        Closing += Shutdown;
    }

    private async void Shutdown(object? sender, WindowClosingEventArgs args)
    {
        if (_disposed || DataContext is not ShellViewModel shell) return;
        args.Cancel = true;
        if (_closing) return;
        _closing = true;
        try { await shell.DisposeAsync(); }
        catch (Exception e) { shell.ServerLog.Write(e.Message); }
        _disposed = true;
        Close();
    }

    private void FollowTimeline(object? sender, ScrollChangedEventArgs e)
    {
        if (e.ExtentDelta.Y > 0 && sender is ScrollViewer scroll) scroll.ScrollToEnd();
    }
}
