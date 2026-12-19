using System.Diagnostics;
using Center.Samples;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GeneralUpdate.Core.Event;
using ServerSample;

namespace Center.ViewModels;

public sealed partial class ShellViewModel : ObservableObject, IAsyncDisposable
{
    private readonly SampleServer _server = new();
    private readonly CancellationTokenSource _lifetime = new();
    private readonly string _root = Directory.CreateTempSubdirectory("GeneralUpdate-Samples-").FullName;
    private DemoAssets? _assets;
    private SamplePage? _active;

    public Language Text => Language.Instance;
    public Preferences Preferences { get; }
    public SampleGroup[] Groups { get; }
    public LogBuffer ServerLog { get; } = new("shell.server.requests");
    public bool CanManage => !Busy && _active == null;
    public bool MissingServer => Selected?.Sample.RequiresServer == true && !Online;
    public bool CanRun => CanManage && _assets != null && Selected is { Unsupported: false } && !MissingServer;
    public bool IsSample => Selected != null;
    public bool IsServer => !IsSample && !IsSettings;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(CanManage), nameof(CanRun))]
    public partial bool Busy { get; private set; }
    [ObservableProperty, NotifyPropertyChangedFor(nameof(CanRun), nameof(MissingServer))]
    public partial bool Online { get; private set; }
    [ObservableProperty] public partial string Address { get; private set; } = "";
    [ObservableProperty] public partial string AssetPath { get; private set; } = "";
    [ObservableProperty] public partial string Error { get; private set; } = "";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsServer))]
    public partial bool IsSettings { get; private set; }
    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsSample), nameof(IsServer), nameof(CanRun), nameof(MissingServer))]
    public partial SamplePage? Selected { get; private set; }

    public ShellViewModel(string settingsPath)
    {
        Preferences = new(settingsPath, DisplayError);
        Groups = SampleCatalog.Discover().GroupBy(s => s.Category)
            .Select(group => new SampleGroup(Language.Lookup($"shell.category.{group.Key.ToString().ToLowerInvariant()}"),
                group.Select(s => new SamplePage(s, this)).ToArray())).ToArray();
        _server.Log += message =>
        {
            ServerLog.Write(message);
            _active?.Log.Write(message);
        };
        Open(Groups.First().Pages.First());
    }

    public void Open(SamplePage? page)
    {
        if (Selected != null) Selected.Selected = false;
        Selected = page;
        IsSettings = false;
        if (page != null) page.Selected = true;
    }

    [RelayCommand]
    private void ShowServer() => Open(null);

    [RelayCommand]
    private void ShowSettings()
    {
        Open(null);
        IsSettings = true;
    }

    private void DisplayError(string message)
    {
        Error = message;
        ServerLog.Write(message);
    }

    [RelayCommand]
    private Task ToggleServerAsync() => ConfigureAsync(!Online, false);

    [RelayCommand]
    private Task RegenerateAsync() => ConfigureAsync(Online, true);

    private async Task ConfigureAsync(bool start, bool regenerate)
    {
        if (!CanManage) return;
        Busy = true;
        Error = "";
        var token = _lifetime.Token;
        try
        {
            if (_assets == null || regenerate)
            {
                ServerLog.Write(Language.Read("shell.server.generating"));
                var path = Path.Combine(_root, Guid.NewGuid().ToString("N"));
                _assets = await Task.Run(() => DemoAssets.GenerateAsync(path, token), token);
                AssetPath = _assets.Root;
                ServerLog.Write($"{AssetPath} · {_assets.V2.Size} B · SHA256 {_assets.V2.Hash}");
            }
            await _server.DisposeAsync();
            Online = false;
            if (start) await Task.Run(() => _server.StartAsync(_assets, token), token);
            var previous = Address;
            Address = _server.Address ?? "";
            Online = _server.Address != null;
            foreach (var page in Groups.SelectMany(group => group.Pages))
                if (page.Address == previous || string.IsNullOrWhiteSpace(page.Address)) page.Address = Address;
            ServerLog.Write(Online ? $"{Language.Read("shell.server.online")} · {Address}" : Language.Read("shell.server.offline"));
        }
        catch (Exception e) { DisplayError(e.Message); }
        finally
        {
            Online = _server.Address != null;
            Busy = false;
        }
    }

    [RelayCommand(IncludeCancelCommand = true)]
    private async Task RunAsync(CancellationToken token)
    {
        if (!CanRun || Selected is not { } page || _assets == null) return;
        _active = page;
        OnPropertyChanged(nameof(CanManage));
        OnPropertyChanged(nameof(CanRun));
        page.Reset();
        using var trace = new SampleTrace(page.Log);
        try
        {
            var address = page.Address.Trim().TrimEnd('/');
            // These examples activate downloaded code or update files. Only trust this instance's loopback port.
            if (page.Sample.RequiresServer && (!Uri.TryCreate(address, UriKind.Absolute, out var uri) ||
                !uri.IsLoopback || uri.Scheme != Uri.UriSchemeHttp || uri.Port != new Uri(Address).Port ||
                uri.PathAndQuery != "/" || uri.UserInfo.Length != 0 || uri.Fragment.Length != 0))
                throw new ArgumentException(Language.Read("shell.sample.address-error"));
            var work = Directory.CreateDirectory(Path.Combine(_root, Guid.NewGuid().ToString("N"))).FullName;
            page.WorkPath = work;
            var context = new SampleContext(page.Log, new Progress<SampleStep>(page.Show), address,
                _assets, work, token, page.Parameter, page.Enabled, _server.Reports);
            Trace.Listeners.Add(trace);
            await Task.Run(() => page.Sample.ExecuteAsync(context), token);
            token.ThrowIfCancellationRequested();
            page.Finish("shell.sample.complete");
        }
        catch (Exception) when (token.IsCancellationRequested) { page.Finish("shell.sample.cancelled"); }
        catch (Exception e) { page.Finish("shell.sample.failed", e); }
        finally
        {
            // Core's event bus is process-wide, so the shell serializes runs and detaches each demo.
            EventManager.Instance.Clear();
            Trace.Listeners.Remove(trace);
            _active = null;
            OnPropertyChanged(nameof(CanManage));
            OnPropertyChanged(nameof(CanRun));
        }
    }

    public async ValueTask DisposeAsync()
    {
        _lifetime.Cancel();
        RunCommand.Cancel();
        foreach (var operation in new[] { RunCommand.ExecutionTask, ToggleServerCommand.ExecutionTask, RegenerateCommand.ExecutionTask })
            if (operation != null) await operation;
        await _server.DisposeAsync();
        _lifetime.Dispose();
        Directory.Delete(_root, true);
    }

    private sealed class SampleTrace(ILogSink sink) : TraceListener
    {
        public override void Write(string? message) => WriteLine(message);
        public override void WriteLine(string? message)
        {
            if (message != null && (message.Contains("Middleware.InvokeAsync") || message.Contains("HttpDownloadExecutor:") ||
                message.Contains("SilentPollOrchestrator:") || message.Contains("ClientStrategy:")))
                sink.Write(message);
        }
    }
}
