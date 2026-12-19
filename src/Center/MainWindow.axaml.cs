using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Center.Samples;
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

    private async void ShowSampleCode(object? sender, RoutedEventArgs e)
    {
        if (sender is not Control { DataContext: SamplePage page } control) return;
        if (TopLevel.GetTopLevel(control) is not Window owner) return;
        var files = SampleSource.Files(page.Sample)
            .Select(file => new CodeFile(file, SampleSource.Load(page.Sample, file))).ToArray();
        await new CodeDialog(files).ShowDialog<bool?>(owner);
    }

    // Opens the run's working directory in the platform's file manager, so files changing while
    // the sample runs can be watched there.
    private void OpenWorkPath(object? sender, RoutedEventArgs e)
    {
        if (sender is not Control { DataContext: SamplePage page } control) return;
        var path = page.WorkPath;
        if (string.IsNullOrEmpty(path) || !Directory.Exists(path)) return;
        try
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception error) when (OperatingSystem.IsLinux())
        {
            // A shell-less system may not have a handler registered for directories.
            try { Process.Start("xdg-open", path); }
            catch (Exception fallback) { page.Log.Write($"{error.Message} · {fallback.Message}"); }
        }
        catch (Exception error) { page.Log.Write(error.Message); }
    }

    private void FollowTimeline(object? sender, ScrollChangedEventArgs e)
    {
        if (e.ExtentDelta.Y > 0 && sender is ScrollViewer scroll) scroll.ScrollToEnd();
    }
}
