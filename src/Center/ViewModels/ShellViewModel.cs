using System.Diagnostics;
using Center.Samples;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GeneralUpdate.Core.Event;
using ServerSample;

namespace Center.ViewModels;

/// <summary>
/// 侧栏分组（照 maxsoleg Module）：可选中模块头（组图标 + 组名）+ 组内页面子菜单。
/// 子菜单只在所属组被选中时展开（由主题样式按主列表 :selected 伪类切换）。
/// </summary>
public sealed partial class NavGroupVM : ObservableObject
{
    private readonly ShellViewModel _shell;

    public IObservable<string?> Title { get; }
    public string Icon { get; }
    public SamplePage[] Pages { get; }

    // 子菜单的选中页：点击子项时经此打开页面；Shell.Open 反向回写（值相同不触发，无循环）。
    [ObservableProperty] public partial SamplePage? ActivePage { get; set; }

    public NavGroupVM(ShellViewModel shell, IGrouping<Category, ISample> group)
    {
        _shell = shell;
        Title = Language.Lookup($"shell.category.{group.Key.ToString().ToLowerInvariant()}");
        Icon = Icons.ForCategory(group.Key);
        Pages = group.Select(s => new SamplePage(s, shell)).ToArray();
    }

    partial void OnActivePageChanged(SamplePage? value)
    {
        if (value != null) _shell.Open(value);
    }
}

/// <summary>侧栏底部的固定导航项：Kind 为 "server" 或 "settings"。</summary>
public sealed record NavLink(string Kind, IObservable<string?> Title, string Icon);

public sealed partial class ShellViewModel : ObservableObject, IAsyncDisposable
{
    private readonly SampleServer _server = new();
    private readonly CancellationTokenSource _lifetime = new();
    private readonly string _root = Directory.CreateTempSubdirectory("GeneralUpdate-Samples-").FullName;
    private DemoAssets? _assets;
    private SamplePage? _active;

    public Language Text => Language.Instance;
    public Preferences Preferences { get; }
    // Sidebar as two-level nav (照 maxsoleg): selectable group headers with a sub-menu each,
    // plus the two fixed links pinned under the divider.
    public NavGroupVM[] NavGroups { get; }
    public NavLink[] FooterNavItems { get; }
    private readonly NavLink _serverLink;
    private readonly NavLink _settingsLink;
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
    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsServer), nameof(SelectedNavLink))]
    public partial bool IsSettings { get; private set; }
    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsSample), nameof(IsServer), nameof(CanRun), nameof(MissingServer))]
    public partial SamplePage? Selected { get; private set; }

    /// <summary>
    /// 主列表选中的组（照 maxsoleg SelectedModule：SelectedItem 双向绑定，切页由该属性 setter 触发）。
    /// 服务端/设置页时主列表不选中任何组。
    /// </summary>
    public NavGroupVM? SelectedGroupNav
    {
        get => Selected is { } page ? NavGroups.FirstOrDefault(group => group.Pages.Contains(page)) : null;
        set
        {
            if (value is null || ReferenceEquals(value, SelectedGroupNav)) return;
            Open(value.ActivePage ?? value.Pages[0]);
            OnPropertyChanged(nameof(SelectedGroupNav));
        }
    }

    /// <summary>底部固定列表的选中项；主列表选中样例页时为 null。</summary>
    public NavLink? SelectedNavLink
    {
        get => IsSettings ? _settingsLink : !IsSample ? _serverLink : null;
        set
        {
            if (value is null || ReferenceEquals(value, SelectedNavLink)) return;
            if (value.Kind == "settings") { Open(null); IsSettings = true; }
            else Open(null);
            OnPropertyChanged(nameof(SelectedNavLink));
        }
    }

    public ShellViewModel(string settingsPath)
    {
        Preferences = new(settingsPath, DisplayError);
        NavGroups = SampleCatalog.Discover().GroupBy(s => s.Category)
            .Select(group => new NavGroupVM(this, group)).ToArray();
        _serverLink = new NavLink("server", Language.Lookup("shell.server.title"), Icons.Terminal);
        _settingsLink = new NavLink("settings", Language.Lookup("shell.settings.title"), Icons.Settings);
        FooterNavItems = [_serverLink, _settingsLink];
        _server.Log += message =>
        {
            ServerLog.Write(message);
            _active?.Log.Write(message);
        };
        Open(NavGroups.First().Pages.First());
    }

    public void Open(SamplePage? page)
    {
        if (Selected != null) Selected.Selected = false;
        Selected = page;
        IsSettings = false;
        if (page != null)
        {
            page.Selected = true;
            // 同步子菜单选中：值相同不触发，故与 OnActivePageChanged → Open 不会互相递归。
            var group = NavGroups.FirstOrDefault(candidate => candidate.Pages.Contains(page));
            if (group != null) group.ActivePage = page;
        }
        OnPropertyChanged(nameof(SelectedGroupNav));
        OnPropertyChanged(nameof(SelectedNavLink));
    }

    [RelayCommand]
    private void ShowServer() => Open(null);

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
            foreach (var page in NavGroups.SelectMany(group => group.Pages))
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
