using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;

namespace Center;

public sealed record CodeFile(string Name, string Code);

// Shared read-only viewer for a sample's embedded sources. Both buttons close it; Copy puts the
// text on the clipboard first. Closing through the title bar or Esc is the same as Cancel.
public sealed partial class CodeDialog : Window
{
    private CodeFile _current = new("", "");

    public CodeDialog()
    {
        InitializeComponent();
        CancelButton.Content = Language.Read("shell.code.cancel");
        CopyButton.Content = Language.Read("shell.code.copy");
    }

    // The first file is the one that opens. The list stays hidden while there is nothing to choose;
    // with it, the window grows so that the code keeps the same width.
    public CodeDialog(IReadOnlyList<CodeFile> files) : this()
    {
        FileList.ItemsSource = files;
        FileList.IsVisible = files.Count > 1;
        if (files.Count > 1) Width = 1180;
        Show(files[0]);
    }

    private void PickFile(object? sender, SelectionChangedEventArgs e)
    {
        if (e.AddedItems.Count > 0 && e.AddedItems[0] is CodeFile file) Show(file);
    }

    private void Show(CodeFile file)
    {
        _current = file;
        var title = Language.Read("shell.code.title");
        Title = $"{title} · {file.Name}";
        HeaderTitle.Text = title;
        HeaderSubtitle.Text = file.Name;
        CodeBox.Text = file.Code;
        CodeBox.CaretIndex = 0;
    }

    private async void CopyCode(object? sender, RoutedEventArgs e)
    {
        try
        {
            var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
            if (clipboard != null) await clipboard.SetTextAsync(_current.Code);
        }
        catch
        {
            // No clipboard in a headless session: the dialog must still close.
        }
        Close(true);
    }

    private void CancelCode(object? sender, RoutedEventArgs e) => Close(false);
}
