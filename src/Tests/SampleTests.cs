using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Center;
using Center.Samples;
using Center.Samples.Bowl;
using Center.ViewModels;
using GeneralUpdate.Bowl;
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
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(sample is BowlSample ? 200 : 25));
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
            if (sample is BowlSample { Output.Tools.Unsupported: true })
            {
                await Assert.ThrowsAsync<PlatformNotSupportedException>(() => sample.ExecuteAsync(context));
                return;
            }
            await sample.ExecuteAsync(context);
            Assert.NotEmpty(steps);
            if (sample is BowlSample bowl)
            {
                Assert.Empty(Directory.GetDirectories(root, "bowl-*"));
                if (bowl.Output.Tools.Missing)
                {
                    Assert.Contains(steps, step => step.Key == "bowl.normal.degraded");
                    Assert.All(bowl.Output.Runs, row =>
                    {
                        Assert.Null(row.Crash);
                        Assert.Null(row.DumpBytes);
                        if (OperatingSystem.IsWindows()) Assert.Null(row.Result);
                        else Assert.True(row.Result is { Success: false, ExitCode: -1, DumpCaptured: false });
                    });
                    return;
                }
                Assert.DoesNotContain(steps, step => step.Key == "bowl.normal.degraded");
                if (bowl is CompareSample)
                    Assert.Equal([DumpType.Full, DumpType.Mini, DumpType.Heap], bowl.Output.Runs.Select(row => row.Type));
                else Assert.Single(bowl.Output.Runs);
                foreach (var row in bowl.Output.Runs)
                {
                    var result = Assert.IsType<BowlResult>(row.Result);
                    output.WriteLine($"{row.Type}: {row.Size}; {string.Join(", ", row.Files.Select(f => f.Name))}");
                    if (!result.DumpCaptured && (row.Type == DumpType.Heap || !OperatingSystem.IsWindows()))
                    {
                        Assert.Null(row.DumpBytes);
                        Assert.NotNull(row.Notice);
                        continue;
                    }
                    Assert.True(result.DumpCaptured);
                    Assert.True(row.DumpBytes > 0);
                    Assert.Equal(row.DumpBytes, row.Files.Single(f => f.Name == Path.GetFileName(result.DumpFilePath)).Bytes);
                    var report = row.Files.Single(f => f.Name == Path.GetFileName(result.CrashReportPath));
                    using var json = JsonDocument.Parse(report.Preview!);
                    Assert.Equal(assets.V2.Version, json.RootElement.GetProperty("ExtendedField").GetString());
                    var crash = Assert.IsType<CrashInfo>(row.Crash);
                    Assert.Equal((result.DumpFilePath, result.CrashReportPath, assets.V2.Version, result.ExitCode),
                        (crash.DumpFilePath, crash.CrashReportPath, crash.Version, crash.ExitCode));
                    Assert.Contains(steps, step => step.Key == "bowl.upgrade.callback" && step.Highlight);
                    Assert.Equal(bowl is UpgradeSample, result.Restored);
                    if (result.Restored) Assert.Equal(assets.V1.Version, row.Files.Single(f => f.Name == "restored.txt").Preview);
                }
            }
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

    [Theory]
    [InlineData("driverInfo.txt")]
    [InlineData("systeminfo.txt")]
    public void BowlDiagnosticPreviewIgnoresFormattingCulture(string name)
    {
        [DllImport("kernel32.dll")]
        static extern int GetOEMCP();

        var codePage = OperatingSystem.IsWindows() ? GetOEMCP() : Encoding.UTF8.CodePage;
        var encoding = codePage == Encoding.UTF8.CodePage
            ? Encoding.UTF8
            : CodePagesEncodingProvider.Instance.GetEncoding(codePage);
        Assert.NotNull(encoding);
        var original = CultureInfo.CurrentCulture;
        var root = Directory.CreateTempSubdirectory("bowl-preview-");
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(codePage == 437 ? "zh-CN" : "en-US");
            var path = Path.Combine(root.FullName, name);
            var bytes = encoding.GetBytes("系统信息 – café");
            File.WriteAllBytes(path, bytes);
            Assert.Equal(encoding.GetString(bytes), Evidence.Read(path).Preview);

            foreach (var withBom in new[] { Encoding.UTF8, Encoding.Unicode })
            {
                File.WriteAllText(path, "系统信息", withBom);
                Assert.Equal("系统信息", Evidence.Read(path).Preview);
            }

            var marker = Path.Combine(root.FullName, "restored.txt");
            File.WriteAllText(marker, "已恢复");
            Assert.Equal("已恢复", Evidence.Read(marker).Preview);
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
            root.Delete(true);
        }
    }

    [Fact]
    public async Task BowlCancellationCleansUpAndAllowsAnotherRun()
    {
        var sample = new NormalSample();
        var tools = sample.Output.Tools;
        if (tools.Unsupported) return;
        var root = Directory.CreateTempSubdirectory("bowl-test-").FullName;
        try
        {
            var assets = await DemoAssets.GenerateAsync(Path.Combine(root, "assets"), default);
            using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            var steps = new InlineProgress<SampleStep>(s =>
            {
                if (s.Key == (tools.Available ? "bowl.normal.released" : "bowl.normal.started")) stop.Cancel();
            });
            var context = new SampleContext(this, steps, "", assets, root, stop.Token, "", true, new Dictionary<int, ReportRequest>());
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => sample.ExecuteAsync(context));
            Assert.Empty(Directory.GetDirectories(root, "bowl-*"));
            if (!tools.Windows || !tools.Available) return;
            foreach (var behavior in new[] { 1, 2 })
            {
                sample.Options.Behavior = behavior;
                await sample.ExecuteAsync(context with { Token = default });
                var run = Assert.Single(sample.Output.Runs);
                Assert.Equal(behavior == 1 ? 0 : 42, run.PeerExitCode);
                Assert.True(run.Result is { DumpCaptured: false });
                Assert.Empty(run.Files);
                Assert.Empty(Directory.GetDirectories(root, "bowl-*"));
            }
        }
        finally { Directory.Delete(root, true); }
    }

    private class TestApp
    {
        public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>().UseHeadless(new());
    }

    [Fact]
    public async Task DesktopWorkflow()
    {
        using var session = HeadlessUnitTestSession.StartNew(typeof(TestApp));
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(65));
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
                var normal = shell.Groups.SelectMany(g => g.Pages).Single(p => p.Sample is NormalSample);
                shell.Open(normal);
                window.UpdateLayout();
                Assert.True(shell.CanRun);
                Assert.True(window.GetVisualDescendants().OfType<BowlForm>().Single().IsEffectivelyVisible);
                var panel = window.GetVisualDescendants().OfType<BowlPanel>().Single();
                Assert.True(panel.IsEffectivelyVisible);
                foreach (var language in new[] { 0, 1 })
                {
                    shell.Preferences.LanguageIndex = language;
                    shell.Preferences.ThemeIndex = language == 0 ? 1 : 2;
                    window.UpdateLayout();
                    Assert.Contains(panel.GetVisualDescendants().OfType<TextBlock>(),
                        block => block.IsEffectivelyVisible && block.Text == Language.Read("bowl.normal.preflight"));
                }
                if (normal.Sample is NormalSample { Output.Tools.Unsupported: false } demo)
                {
                    await shell.RunCommand.ExecuteAsync(null);
                    await Dispatcher.UIThread.InvokeAsync(window.UpdateLayout, DispatcherPriority.Background);
                    Assert.True(normal.Timeline.Last().Key == "shell.sample.complete", normal.Log.Text);
                    Assert.NotEmpty(normal.Log.Text);
                    Assert.Contains(normal.Timeline, t => t.Key == "bowl.normal.monitor");
                    if (demo.Output.Tools.Missing)
                    {
                        Assert.Contains(panel.GetVisualDescendants().OfType<TextBlock>(),
                            block => block.IsEffectivelyVisible && block.Text == Language.Read("bowl.normal.degraded"));
                        var warning = panel.GetVisualDescendants().OfType<Border>()
                            .Single(b => b.IsEffectivelyVisible && b.BorderThickness.Left == 4);
                        Assert.NotNull(warning.BorderBrush);
                        Assert.NotNull(warning.Background);
                    }
                    else if (demo.Output.Tools.Windows)
                    {
                        var result = Assert.Single(demo.Output.Runs);
                        Assert.True(result.Result?.DumpCaptured, result.ResultText);
                        Assert.Contains(panel.GetVisualDescendants().OfType<SelectableTextBlock>(),
                            block => block.IsEffectivelyVisible && block.Text == result.ResultText);
                        var report = panel.GetVisualDescendants().OfType<Expander>()
                            .Single(expander => expander.Header?.ToString()?.EndsWith("_fail.json") == true);
                        report.IsExpanded = true;
                        window.UpdateLayout();
                        Assert.Contains(report.GetVisualDescendants().OfType<SelectableTextBlock>(),
                            block => block.Text?.Contains("ExtendedField") == true);
                    }
                }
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
