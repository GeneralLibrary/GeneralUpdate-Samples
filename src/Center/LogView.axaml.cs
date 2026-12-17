using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Center.ViewModels;

namespace Center;

public sealed partial class LogView : UserControl
{
    public LogView() => InitializeComponent();

    private void FollowLog(object? sender, TextChangedEventArgs e)
    {
        if (sender is TextBox box) box.CaretIndex = box.Text?.Length ?? 0;
    }

    private async void CopyLog(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not LogBuffer log) return;
        try
        {
            var clipboard = TopLevel.GetTopLevel(this)?.Clipboard ?? throw new InvalidOperationException(nameof(IClipboard));
            await clipboard.SetTextAsync(log.Text);
        }
        catch (Exception error) { log.Write(error.Message); }
    }
}
