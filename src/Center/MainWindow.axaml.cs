using System.Diagnostics;
using Avalonia;
using Avalonia.Media;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Center.Samples;
using Center.ViewModels;

namespace Center;

public sealed partial class MainWindow : Window
{
    private bool _closing;
    private bool _disposed;

    /// <summary>透明窗口四周的留白：给窗体投影留出绘制空间（大于等于偏移+模糊）。</summary>
    private static readonly Thickness ChromeMargin = new(24);
    /// <summary>窗框内的三区间距（窗框 Padding 6 + 内部 16 = 视觉 22，与页面外边距一致）。</summary>
    private static readonly Thickness InnerMargin = new(16);

    public MainWindow()
    {
        InitializeComponent();
        Opened += async (_, _) =>
        {
            if (DataContext is ShellViewModel shell) await shell.ToggleServerCommand.ExecuteAsync(null);
        };
        // 最大化：取消透明留白/圆角/阴影，窗体贴合工作区（留 8px 底色边维持卡片呼吸感）。
        PropertyChanged += (_, e) =>
        {
            if (e.Property.Name != nameof(WindowState)) return;
            var maximized = WindowState == WindowState.Maximized;
            RootChrome.Margin = maximized ? new Thickness(0) : ChromeMargin;
            if (maximized)
            {
                RootFrame.CornerRadius = new CornerRadius(0);
                RootFrame.BoxShadow = default;
                RootFrame.Padding = new Thickness(0);
            }
            else
            {
                RootFrame.CornerRadius = new CornerRadius(18);
                Application.Current!.TryGetResource("GuShadowWindow", ActualThemeVariant, out var shadow);
                RootFrame.BoxShadow = (BoxShadows)shadow!;
                RootFrame.Padding = new Thickness(6);
            }
            Root.Margin = maximized ? new Thickness(8) : InnerMargin;
            MaximizeIcon.IsVisible = !maximized;
            RestoreIcon.IsVisible = maximized;
        };
    }

    // 子菜单行点击：行内空白处命中的是子项模板部件而非文字，Avalonia 的 ListBox 指针选择
    // 对这种 source 不生效（点文字才行），因此按命中元素的 DataContext 手动分派切页。
    private void OnNavSubPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (e.Source is StyledElement { DataContext: SamplePage page })
        {
            page.Shell.Open(page);
            e.Handled = true;
        }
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

    private void OnTitleBarPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            BeginMoveDrag(e);
        }
    }

    private void OnTitleBarDoubleTapped(object? sender, TappedEventArgs e)
    {
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    }

    private void OnMinimizeClick(object? sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void OnMaximizeRestoreClick(object? sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void OnCloseClick(object? sender, RoutedEventArgs e) => Close();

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
