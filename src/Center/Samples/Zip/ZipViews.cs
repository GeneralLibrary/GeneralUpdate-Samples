using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Center.ViewModels;
using GeneralZip;
using Ursa.Controls;

namespace Center.Samples.Zip;

public sealed partial class ZipForm : UserControl
{
    public ZipForm()
    {
        InitializeComponent();
        Loaded += (_, _) => InitializeSample();
        DataContextChanged += (_, _) => InitializeSample();
    }

    private void InitializeSample()
    {
        if (DataContext is not ZipSample sample ||
            TopLevel.GetTopLevel(this) is not Window { DataContext: ShellViewModel shell } owner) return;
        if (sample is EncryptionSample encryption)
        {
            // PasswordRequired is synchronous on the sample worker, never on the UI dispatcher.
            encryption.AskPassword = (attempt, token) => Dispatcher.UIThread.InvokeAsync(async () =>
            {
                token.ThrowIfCancellationRequested();
                var input = new TextBox { PasswordChar = '●', Width = 300, PlaceholderText = Language.Read("zip.encryption.enter") };
                var options = new DialogOptions
                {
                    Title = $"{Language.Read("zip.encryption.ask")} · {attempt}",
                    Button = DialogButton.OKCancel,
                    Mode = DialogMode.Question
                };
                using var registration = token.Register(() => Dispatcher.UIThread.Post(() =>
                    (TopLevel.GetTopLevel(input) as StandardDialogWindow)?.Close()));
                var content = new StackPanel
                {
                    Spacing = 8,
                    Children =
                    {
                        new SelectableTextBlock { Text = $"{Language.Read("zip.encryption.password")} {sample.DemoPassword}" },
                        input
                    }
                };
                var result = await Dialog.ShowStandardAsync(content, null, owner, options);
                if (result == DialogResult.OK) return input.Text ?? "";
                shell.RunCommand.Cancel();
                return null;
            }).GetAwaiter().GetResult();
        }
        if (shell.AssetPath.Length == 0) return;
        try { ZipFixtures.Prepare(shell.AssetPath, default); }
        catch (Exception e) when (e is ArchiveException or IOException or UnauthorizedAccessException)
        {
            sample.Output.Error = e.Message;
        }
    }
}

public sealed partial class ZipPanel : UserControl
{
    public ZipPanel() => InitializeComponent();

    private async void PreviewEntry(object? sender, RoutedEventArgs e)
    {
        if (sender is not Control { DataContext: ZipEntry item } || DataContext is not ZipOutput output) return;
        try { await output.PreviewAsync(item); }
        catch (Exception ex) when (ex is ArchiveException or IOException or UnauthorizedAccessException)
        {
            output.Error = ex.Message;
        }
    }
}
