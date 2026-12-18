using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;

namespace Center;

// Shared read-only viewer for a sample's embedded source. Both buttons close it; Copy puts the
// text on the clipboard first. Closing through the title bar or Esc is the same as Cancel.
public sealed partial class CodeDialog : Window
{
    private string _code = "";

    public CodeDialog()
    {
        InitializeComponent();
        CancelButton.Content = Language.Read("shell.code.cancel");
        CopyButton.Content = Language.Read("shell.code.copy");
    }

    public CodeDialog(string fileName, string code) : this()
    {
        _code = code;
        Title = $"{Language.Read("shell.code.title")} · {fileName}";
        CodeBox.Text = code;
        CancelButton.Content = Language.Read("shell.code.cancel");
        CopyButton.Content = Language.Read("shell.code.copy");
    }

    private async void CopyCode(object? sender, RoutedEventArgs e)
    {
        try
        {
            var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
            if (clipboard != null) await clipboard.SetTextAsync(_code);
        }
        catch
        {
            // No clipboard in a headless session: the dialog must still close.
        }
        Close(true);
    }

    private void CancelCode(object? sender, RoutedEventArgs e) => Close(false);
}
