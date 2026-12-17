using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Center;
using Center.Samples;
using Center.ViewModels;
using GeneralUpdate.Core.Configuration;
using GeneralUpdate.Core.Event;
using ServerSample;
using Xunit;
using Xunit.Abstractions;

namespace Tests;

public sealed class SampleTests(ITestOutputHelper output) : ILogSink
{
    void ILogSink.Write(string message) => output.WriteLine(message);

    public static IEnumerable<object[]> Samples => SampleCatalog.Discover().Select(s => new object[] { s.Key });

    [Theory]
    [MemberData(nameof(Samples))]
    public async Task RunWithDefaults(string key)
    {
        var sample = SampleCatalog.Discover().Single(s => s.Key == key);
        Assert.True(SampleCatalog.LibraryVersion(sample.Category) >= sample.MinimumLibraryVersion);
        var root = Directory.CreateTempSubdirectory("sample-test-").FullName;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(25));
        var requests = new ConcurrentQueue<string>();
        var reports = new ConcurrentQueue<ReportRequest>();
        var steps = new ConcurrentQueue<SampleStep>();
        try
        {
            var assets = await DemoAssets.GenerateAsync(Path.Combine(root, "assets"), timeout.Token);
            await using var server = new SampleServer();
            server.Log += message => { requests.Enqueue(message); output.WriteLine(message); };
            server.Reported += reports.Enqueue;
            if (sample.RequiresServer) await server.StartAsync(assets, timeout.Token);
            var context = new SampleContext(this, new InlineProgress<SampleStep>(s => { steps.Enqueue(s); output.WriteLine(s.ToString()); }),
                server.Address ?? "", assets, root, timeout.Token, sample.DefaultParameter, true, server.Reports);
            await sample.ExecuteAsync(context);
            Assert.NotEmpty(steps);
            if (key == "core.standard-update")
            {
                Assert.Contains(requests, r => r.StartsWith("POST /Upgrade/Verification"));
                Assert.Contains(requests, r => r.StartsWith($"GET /File/Download/{assets.V2.Hash}"));
                var id = reports.First(r => r.Status == 1).RecordId;
                Assert.Contains(reports, r => r.RecordId == id && id > 0 && r.Status == 2 && r.Type == 1);
                Assert.Equal(assets.V2.Version, ManifestInfo.Load(Path.Combine(root, "app", ManifestInfo.FileName))?.UpgradeClientVersion);
                Assert.Equal(File.ReadAllBytes(Path.Combine(DemoAssets.Target, "appdata.json")),
                    File.ReadAllBytes(Path.Combine(root, "app", "appdata.json")));
            }

            if (key == "core.resume") Assert.Contains(requests, r => r.Contains($"bytes={assets.V2.Size / 2}-") && r.EndsWith("206"));
            if (key == "core.push") Assert.Contains(reports, r => r.Type == 2 && r.Status == 2);
            if (key == "extension.lifecycle") Assert.False(Directory.Exists(Path.Combine(root, "extensions", DemoAssets.PluginId)));
        }
        finally
        {
            EventManager.Instance.Clear();
            Directory.Delete(root, true);
        }
    }

    private class TestApp
    {
        public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>().UseHeadless(new());
    }

    [Fact]
    public async Task DesktopWorkflow()
    {
        using var session = HeadlessUnitTestSession.StartNew(typeof(TestApp));
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(35));
        var root = Directory.CreateTempSubdirectory("desktop-test-").FullName;
        var settings = Path.Combine(root, "settings.json");
        try
        {
            await session.Dispatch(async () =>
            {
                var shell = new ShellViewModel(settings);
                var window = new MainWindow { DataContext = shell };
                window.Show();
                await shell.ToggleServerCommand.ExecutionTask!;
                Assert.True(shell.Online, shell.Error);
                var page = shell.Selected!;
                var run = window.GetVisualDescendants().OfType<Button>().Single(b => b.Command == shell.RunCommand);
                Assert.True(run.IsEffectivelyEnabled);
                await shell.RunCommand.ExecuteAsync(null);
                Assert.Equal("shell.sample.complete", page.Timeline.Last().Key);
                Assert.Contains("/Upgrade/Report", page.Log.Text);
                Assert.Contains(page.Timeline, item => item.Key == "core.standard-update.report" && item.Done);
                Assert.Equal(100, page.Percent);
                await shell.ToggleServerCommand.ExecuteAsync(null);
                Assert.True(shell.MissingServer);
                Assert.False(run.IsEffectivelyEnabled);
                shell.Open(shell.Groups.SelectMany(g => g.Pages).First(p => !p.Sample.RequiresServer));
                Assert.True(shell.CanRun);
                var previous = shell.AssetPath;
                await shell.RegenerateCommand.ExecuteAsync(null);
                Assert.NotEqual(previous, shell.AssetPath);
                shell.Open(page);
                await shell.ToggleServerCommand.ExecuteAsync(null);
                Assert.Equal(shell.Address, page.Address);
                page.Parameter = "1.invalid";
                await shell.RunCommand.ExecuteAsync(null);
                Assert.True(page.Timeline.Last().Failed);
                Assert.Contains(nameof(FormatException), page.Log.Text);
                shell.Preferences.LanguageIndex = 0;
                Assert.Contains("示例中心", window.Title);
                shell.Preferences.LanguageIndex = 1;
                Assert.Contains("Sample Center", window.Title);
                shell.Preferences.ThemeIndex = 1;
                Assert.Equal(ThemeVariant.Light, Application.Current!.RequestedThemeVariant);
                shell.Preferences.ThemeIndex = 0;
                Assert.Equal(ThemeVariant.Default, Application.Current.RequestedThemeVariant);
                shell.Preferences.ThemeIndex = 2;
                var restored = new Preferences(settings, Assert.Fail);
                Assert.Equal(2, restored.ThemeIndex);
                Assert.Equal(1, restored.LanguageIndex);
                Assert.Equal(ThemeVariant.Dark, Application.Current.RequestedThemeVariant);
                shell.Open(shell.Groups.SelectMany(g => g.Pages).Single(p => p.Sample.Key == "core.resume"));
                var transfer = shell.RunCommand.ExecuteAsync(null);
                shell.RunCommand.Cancel();
                await transfer;
                Assert.Equal("shell.sample.cancelled", shell.Selected!.Timeline.Last().Key);
                Assert.True(shell.CanRun);
                var closed = new TaskCompletionSource();
                window.Closed += (_, _) => closed.TrySetResult();
                window.Close();
                await closed.Task.WaitAsync(timeout.Token);
                return true;
            }, timeout.Token);
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public async Task CompatibilityRoutesAndRestart()
    {
        var root = Directory.CreateTempSubdirectory("protocol-test-").FullName;
        try
        {
            var assets = await DemoAssets.GenerateAsync(root, default);
            await using var server = new SampleServer();
            await server.StartAsync(assets);
            using var http = new HttpClient();
            var verify = await http.PostAsJsonAsync($"{server.Address}/Update/Verification", new { version = "1.0", future = 42 });
            var body = await verify.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(assets.V2.Hash, body.GetProperty("body")[0].GetProperty("hash").GetString());
            var report = await http.PostAsJsonAsync($"{server.Address}/Update/Report", new { extra = true });
            Assert.True((await report.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("body").GetBoolean());
            var market = await http.PostAsJsonAsync($"{server.Address}/Extension/Query", new { future = 42 });
            Assert.Equal(1, (await market.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("body").GetProperty("totalCount").GetInt32());
            var plugin = await http.GetFromJsonAsync<JsonElement>($"{server.Address}/Extension/Query?id=HelloPlugin&version=1.0.0");
            Assert.Equal(assets.PluginV1.Hash, plugin.GetProperty("body").GetProperty("items")[0].GetProperty("hash").GetString());
            Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync($"{server.Address}/File/Download/unknown")).StatusCode);
            await server.DisposeAsync();
            Assert.Null(server.Address);
            await server.StartAsync(assets);
            var oss = await http.GetFromJsonAsync<JsonElement>($"{server.Address}/oss/versions.json");
            Assert.Equal($"{server.Address}/File/Download/{assets.V2.Hash}", oss[1].GetProperty("Url").GetString());
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public async Task CancellingSilentPollingWaitsForTheActiveCycle()
    {
        var root = Directory.CreateTempSubdirectory("silent-cancel-").FullName;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(timeout.Token);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var release = new ManualResetEventSlim();
        try
        {
            var assets = await DemoAssets.GenerateAsync(Path.Combine(root, "assets"), timeout.Token);
            await using var server = new SampleServer();
            await server.StartAsync(assets, timeout.Token);
            // Hold the real poll cycle inside synchronous dispatch while the caller requests Stop.
            EventManager.Instance.AddListener<GeneralUpdate.Core.Download.UpdateInfoEventArgs>((_, _) =>
            {
                entered.TrySetResult();
                release.Wait(timeout.Token);
            });
            var sample = new SilentSample();
            var run = sample.ExecuteAsync(new(this, new InlineProgress<SampleStep>(_ => { }),
                server.Address!, assets, root, stop.Token, sample.DefaultParameter, true, server.Reports));
            await entered.Task.WaitAsync(timeout.Token);
            stop.Cancel();
            var returnedEarly = await Task.WhenAny(run, Task.Delay(250, timeout.Token)) == run;
            release.Set();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run.WaitAsync(TimeSpan.FromSeconds(10)));
            Assert.True(run.IsCanceled);
            Assert.False(returnedEarly, "The shell could start another sample while the poll was still dispatching.");
        }
        finally
        {
            release.Set();
            EventManager.Instance.Clear();
            Directory.Delete(root, true);
        }
    }
}
