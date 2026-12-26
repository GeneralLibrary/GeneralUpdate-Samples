using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Center;
using Center.Samples;
using Center.Samples.Bowl;
using Center.Samples.Drivelution;
using Center.Samples.Native;
using Center.Samples.Zip;
using Center.ViewModels;
using GeneralUpdate.Bowl;
using GeneralUpdate.Core;
using GeneralUpdate.Core.Configuration;
using GeneralUpdate.Core.Event;
using GeneralUpdate.Core.Hooks;
using GeneralUpdate.Drivelution.Abstractions.Models;
using ServerSample;
using UpdaterUpgrade;
using Xunit;
using Xunit.Abstractions;

namespace Tests;

public sealed class SampleTests(ITestOutputHelper output) : ILogSink
{
    void ILogSink.Write(string message) => output.WriteLine(message);

    public static IEnumerable<object[]> Samples => SampleCatalog.Discover().Select(s => new object[] { s.Key });

    [Fact]
    public void EverySampleShipsItsSource()
    {
        foreach (var sample in SampleCatalog.Discover())
        {
            var files = SampleSource.Files(sample);
            Assert.EndsWith(".cs", files[0]);
            Assert.Contains($"class {sample.GetType().Name}", SampleSource.Load(sample, files[0]));
            // Every file the dialog lists is embedded.
            foreach (var file in files) Assert.False(string.IsNullOrWhiteSpace(SampleSource.Load(sample, file)), file);
        }
        // The native samples add the program of their language and the two updater processes.
        Assert.Equal([
            "Native/NativeSample.cs", "Native/Sources/rust/main.rs", "Native/Updater/Client/Options.cs",
            "Native/Updater/Client/Program.cs", "Native/Updater/Upgrade/Program.cs", "Native/Updater/Upgrade/MainProgram.cs",
            "Native/Updater/Upgrade/MainProgramHooks.cs"
        ], SampleSource.Files(new RustSample()));
        Assert.Contains("fn main", SampleSource.Load(new RustSample(), "Native/Sources/rust/main.rs"));
        Assert.Equal(3, SampleSource.Files(new GoSample()).Count(file => file.Contains("/Sources/go/")));
        Assert.Contains("func main", SampleSource.Load(new GoSample(), "Native/Sources/go/main.go"));
        Assert.Equal(["Native/Sources/cpp/main.cpp", "Native/Sources/cpp/core/core.cpp", "Native/Sources/cpp/core/core.h"],
            SampleSource.Files(new CppSample()).Take(4).Skip(1));
        Assert.Contains("int main", SampleSource.Load(new CppSample(), "Native/Sources/cpp/main.cpp"));
        Assert.Contains("Hooks<MainProgramHooks>", SampleSource.Load(new CppSample(), "Native/Updater/Upgrade/Program.cs"));
    }

    [Theory]
    [MemberData(nameof(Samples))]
    public async Task RunWithDefaults(string key)
    {
        var sample = SampleCatalog.Discover().Single(s => s.Key == key);
        Assert.True(SampleCatalog.LibraryVersion(sample.Category) >= sample.MinimumLibraryVersion);
        var root = Directory.CreateTempSubdirectory("sample-test-").FullName;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(sample is BowlSample ? 200 : sample is NativeSample ? 90 : 25));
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
            if (sample is BowlSample { Output.Tools.Unsupported: true } or DrivelutionSample { Output.Environment.Supported: false })
            {
                await Assert.ThrowsAsync<PlatformNotSupportedException>(() => sample.ExecuteAsync(context));
                return;
            }
            if (sample is EncryptionSample encryption) encryption.AskPassword = (_, _) => encryption.DemoPassword;
            await sample.ExecuteAsync(context);
            Assert.NotEmpty(steps);
            if (sample is ZipSample zip)
            {
                Assert.False(sample.RequiresServer);
                Assert.All(zip.Output.Results.Where(r => r.Key != "zip.browser.guard"), r => Assert.True(r.Result.Success));
                if (!zip.Native)
                {
                    Assert.False(zip.SevenZip);
                    Assert.False(zip.Choices.Single(f => f.Name == "RAR").Available);
                    Assert.All(zip.Choices.Where(f => f.Codec), f => Assert.False(f.Writable));
                }
                switch (zip)
                {
                    case FlowSample:
                        Assert.Contains(steps, s => s.Key == "zip.flow.compress" && s.Percent is > 0 and < 40 && s.BytesPerSecond > 0);
                        Assert.Equal(["zip.flow.test", "zip.flow.extract"], zip.Output.Results.Select(s => s.Key));
                        Assert.Equal(Directory.GetFiles(Path.Combine(root, "extracted"), "*", SearchOption.AllDirectories).Length,
                            zip.Output.Results.Last().Result.ProcessedCount);
                        break;
                    case MatrixSample:
                        Assert.Equal(zip.Choices.Where(f => f.Writable).Select(f => f.Name), zip.Output.Measurements.Select(m => m.Format));
                        foreach (var row in zip.Output.Measurements)
                        {
                            var format = zip.Choices.Single(f => f.Name == row.Format);
                            Assert.Equal(new FileInfo(Path.Combine(root, "mixed" + format.Extension)).Length, row.Bytes);
                            Assert.True(row.Milliseconds > 0);
                        }
                        break;
                    case BrowserSample:
                        Assert.True(zip.Output.Rejected);
                        Assert.False(File.Exists(Path.Combine(root, "evil.txt")));
                        Assert.Equal(1, zip.Output.Results.Last().Result.FailedCount);
                        var entry = zip.Output.Entries.Single(e => e.Entry.Name == ZipFixtures.LegacyName);
                        await zip.Output.PreviewAsync(entry);
                        Assert.Contains("GeneralZip · 中文文件名", zip.Output.Preview);
                        break;
                    case MaintenanceSample:
                        using (var reader = GeneralZip.GeneralZipReader.Open(Path.Combine(root, zip.SevenZip ? "converted.7z" : "edit.zip")))
                            Assert.Equal("binary.bin", Assert.Single(reader.Entries).Name);
                        break;
                    case SpecialSample:
                        Assert.Equal(4, zip.Output.Cards.Length);
                        Assert.True(File.Exists(Path.Combine(root, "gbk", ZipFixtures.LegacyName)));
                        Assert.True(File.Exists(Path.Combine(root, "x.zip.002")));
                        break;
                }
            }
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
            if (sample is DrivelutionSample { Output.Environment.Supported: true } driver)
            {
                var windows = OperatingSystem.IsWindows();
                switch (sample)
                {
                    // lsmod need not exist on a Linux runner; the Windows driver store is never empty.
                    case InventorySample inventory:
                        Assert.Equal(windows ? "Windows" : "Linux", inventory.Output.Environment.Platform);
                        Assert.All(inventory.Output.Drivers, row => Assert.False(string.IsNullOrEmpty(row.Identity)));
                        if (windows) Assert.NotEmpty(inventory.Output.Drivers);
                        break;
                    // The switch damaged the copy after its hash was published.
                    case ValidateSample validate:
                        Assert.Equal([false, false, false, false, false], validate.Output.Verdicts.Select(v => v.Passed));
                        break;
                    // The switch published a stale hash: the mirror's file is rejected and removed.
                    case DownloadSample download:
                        Assert.Equal(Language.Read("drivelution.download.mismatch"), download.Output.Notice);
                        Assert.Empty(Directory.GetFileSystemEntries(Path.Combine(root, "downloads")));
                        Assert.Contains(requests, r => r.Contains("/File/Download/") && r.Contains("bytes=") && r.EndsWith("206"));
                        break;
                    case PipelineSample { Output.Result.Result: var updated } pipeline:
                        Assert.Equal(UpdateStatus.Succeeded, updated.Status);
                        Assert.Equal(assets.DriverV2.Version, updated.InstalledVersion);
                        Assert.Equal(BackupManifest.SourcePackage, pipeline.Output.Backup!.Manifest.Source);
                        // INF, catalog and binary on Windows; the self-contained package on Linux.
                        Assert.Equal(windows ? 3 : 1, pipeline.Output.Backup.Files.Length);
                        Assert.Contains(pipeline.Output.Commands, c => c.Text.Contains(windows ? "/add-driver " : "dpkg -i "));
                        Assert.All(pipeline.Output.Commands, c => Assert.True(c.Succeeded, c.Text));
                        break;
                    case BatchSample { Output.Batch.Result: var batch }:
                        // Parallel: results still arrive by priority, not by completion or input order.
                        Assert.Equal(["generalupdatedemonetcard", "generalupdatedemosensor", "generalupdatedemocamera"],
                            batch.Results.Select(r => r.DriverInfo.Name));
                        Assert.Equal((false, 2, 1), (batch.AllSucceeded, batch.SucceededCount, batch.FailedCount));
                        var camera = batch.Results.Single(r => r.DriverInfo.Name == "generalupdatedemocamera").Result!;
                        Assert.True(camera.RolledBack);
                        // Windows verifies the device and rolls back; Linux's package manager refuses the package.
                        Assert.Equal(windows ? UpdateStatus.RolledBack : UpdateStatus.Failed, camera.Status);
                        Assert.StartsWith("3 backups · PurgeBackupsAsync(keep = 1) deleted 1 · 2 left · pinned ", driver.Output.Retention);
                        break;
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
            if (sample is NativeSample native)
            {
                // Three processes and Core's pipeline ran to the end; the installation was removed afterwards.
                Assert.Contains(requests, r => r.Contains($"\"AppType\":1") && r.Contains($"\"ProductId\":\"{native.Id}\""));
                foreach (var step in new[] { "native.shared.client", "native.shared.hash", "native.shared.extract", "native.shared.apply",
                             "native.shared.relaunch", "native.shared.restarted", "native.shared.verify" })
                    Assert.Contains(steps, s => s.Key == step);
                var stopped = steps.Single(s => s.Key == "native.shared.stopped");
                Assert.Contains("exit 0 · cooperative", stopped.Detail);
                Assert.Contains(reports, r => r.Status == 2);
                Assert.Empty(Directory.GetDirectories(root, "native-*"));
            }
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
    public async Task ZipRoundTripsWritableFormatsAndNegotiatesPasswords()
    {
        var root = Directory.CreateTempSubdirectory("zip-test-").FullName;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        try
        {
            var assets = await DemoAssets.GenerateAsync(Path.Combine(root, "assets"), timeout.Token);
            var fixtures = ZipFixtures.Prepare(assets.Root, timeout.Token);
            SampleContext Context(string folder) => new(this, new InlineProgress<SampleStep>(_ => { }), "", assets,
                Directory.CreateDirectory(Path.Combine(root, folder)).FullName, timeout.Token, "", false, new Dictionary<int, ReportRequest>());
            foreach (var format in ZipSample.Formats.Where(f => f.Writable))
            {
                output.WriteLine(format.Name);
                var flow = new FlowSample { Format = format, Source = format.SingleFile ? fixtures.TextFile : "" };
                var context = Context(format.Name);
                await flow.ExecuteAsync(context);
                var files = Directory.GetFiles(Path.Combine(context.WorkPath, "extracted"), "*", SearchOption.AllDirectories);
                var file = format.SingleFile ? Assert.Single(files) : files.Single(f => Path.GetFileName(f) == "readme.txt");
                context.VerifyFile(file, fixtures.TextFile);
            }
            var sample = new EncryptionSample();
            foreach (var (algorithm, header) in new[] { (0, false), (1, false), (2, false), (3, false), (3, true) })
            {
                if ((algorithm == 3 && !sample.SevenZip) || (algorithm == 2 && !sample.Native)) continue;
                output.WriteLine($"Algorithm={algorithm}, header={header}");
                sample.Algorithm = algorithm;
                sample.EncryptHeader = header;
                var prompts = 0;
                sample.AskPassword = (_, _) => { prompts++; return sample.DemoPassword; };
                await sample.ExecuteAsync(Context($"secret-{algorithm}-{header}"));
                Assert.Equal(algorithm == 2 ? 0 : 1, prompts);
            }
            sample.Algorithm = 0;
            sample.AskPassword = (_, _) => "incorrect";
            var wrong = Context("wrong");
            await Assert.ThrowsAsync<GeneralZip.InvalidPasswordException>(() => sample.ExecuteAsync(wrong));
            Assert.Equal(Language.Read("zip.encryption.wrong"), sample.Output.Error);
            Assert.False(File.Exists(Path.Combine(wrong.WorkPath, "unlocked", "readme.txt")));
        }
        finally { Directory.Delete(root, true); }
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

    [Fact]
    public async Task NativeProgramThatIgnoresTheStopFileIsEndedByUpgrade()
    {
        var root = Directory.CreateTempSubdirectory("native-test-").FullName;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(90));
        try
        {
            var assets = await DemoAssets.GenerateAsync(Path.Combine(root, "assets"), timeout.Token);
            await using var server = new SampleServer();
            await server.StartAsync(assets, timeout.Token);
            // A success report that an earlier run left in the server must not count for this one.
            using var http = new HttpClient(new SocketsHttpHandler { UseProxy = false });
            await http.PostAsJsonAsync($"{server.Address}/Upgrade/Report", new { RecordId = 1, Status = 2, Type = 1 }, timeout.Token);
            var steps = new ConcurrentQueue<SampleStep>();
            // The switch off: the program ignores generalupdate.stop, so Upgrade ends it after the grace period.
            var sample = new RustSample();
            await sample.ExecuteAsync(new(this, new InlineProgress<SampleStep>(steps.Enqueue), server.Address!, assets, root,
                timeout.Token, "", false, server.Reports));
            var stopped = steps.Single(s => s.Key == "native.shared.stopped");
            Assert.Contains("forced", stopped.Detail);
            if (OperatingSystem.IsWindows()) Assert.Contains("exit -1", stopped.Detail);
            Assert.Contains(steps, s => s.Key == "native.shared.restarted");
            Assert.Empty(Directory.GetDirectories(root, "native-*"));
        }
        finally
        {
            EventManager.Instance.Clear();
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public async Task StoppingANativeSampleLeavesNothingRunning()
    {
        var root = Directory.CreateTempSubdirectory("native-stop-").FullName;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(90));
        try
        {
            var assets = await DemoAssets.GenerateAsync(Path.Combine(root, "assets"), timeout.Token);
            await using var server = new SampleServer();
            await server.StartAsync(assets, timeout.Token);
            // The moment is a race between Upgrade starting the new version and the cleanup listing
            // processes by name: three runs give it three chances to go wrong.
            foreach (var round in new[] { 1, 2, 3 })
            {
                var work = Directory.CreateDirectory(Path.Combine(root, $"stop-{round}")).FullName;
                var install = Path.Combine(work, "native-rust");
                // Stop right after the files were replaced: Upgrade starts the new version any moment.
                using var stop = CancellationTokenSource.CreateLinkedTokenSource(timeout.Token);
                var steps = new InlineProgress<SampleStep>(step =>
                {
                    if (step.Key == "native.shared.relaunch") stop.Cancel();
                });
                await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new RustSample().ExecuteAsync(new(this, steps,
                    server.Address!, assets, work, stop.Token, "", true, server.Reports)));

                // The launchers are gone, and with them the last one that could start a new version.
                var prefix = Path.TrimEndingDirectorySeparator(install) + Path.DirectorySeparatorChar;
                for (var attempt = 0; attempt < 50; attempt++)
                {
                    var running = 0;
                    foreach (var process in Process.GetProcessesByName("rust-app"))
                    {
                        using (process)
                        {
                            try { if (process.MainModule?.FileName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) == true) running++; }
                            catch (Exception error) when (error is Win32Exception or InvalidOperationException) { }
                        }
                    }
                    if (running == 0) break;
                    Assert.True(attempt < 49, $"Round {round}: the new version outlived the stopped sample.");
                    await Task.Delay(100);
                }
                Assert.False(Directory.Exists(install));
                Assert.Empty(Directory.GetDirectories(work, "native-*"));
            }
        }
        finally
        {
            EventManager.Instance.Clear();
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public async Task UpgradeReportsAFailingHookInsteadOfSuccess()
    {
        // Core logs an exception from a hook, cancels the update and dispatches nothing: the hook
        // itself has to leave the reason where the Upgrade's Program looks for it.
        var root = Directory.CreateTempSubdirectory("hook-test-").FullName;
        try
        {
            var hooks = new MainProgramHooks();
            // No manifest in the directory: locating the program fails inside the hook.
            var context = new HookContext("Upgrade.exe", root, "1.0.0.0", "2.0.0.0", AppType.Upgrade);
            Assert.False(await hooks.OnBeforeUpdateAsync(context));
            Assert.Contains(ManifestInfo.FileName, MainProgramHooks.Error);
            Assert.False(MainProgramHooks.Applied);
            await hooks.OnAfterUpdateAsync(context);
            Assert.True(MainProgramHooks.Applied);
        }
        finally { Directory.Delete(root, true); }
    }

    private class TestApp
    {
        public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>().UseHeadless(new());
    }

    private static void AssertVisible(Control panel, string text) =>
        Assert.Contains(panel.GetVisualDescendants().OfType<TextBlock>(), b => b.IsEffectivelyVisible && b.Text == text);

    // Opens the shared code viewer from the page header, optionally picks a file from its list, then
    // closes it with the chosen dialog button.
    private static async Task ShowCodeDialog(MainWindow window, string button,
        CancellationToken token, string expected, string? pick = null)
    {
        var open = window.GetVisualDescendants().OfType<Button>().Single(b =>
            b.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text == Language.Read("shell.sample.code")));
        open.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        CodeDialog? dialog;
        while ((dialog = window.OwnedWindows.OfType<CodeDialog>().SingleOrDefault()) == null)
            await Task.Delay(10, token);
        await Dispatcher.UIThread.InvokeAsync(window.UpdateLayout, DispatcherPriority.Background);
        var code = dialog!.GetVisualDescendants().OfType<TextBox>().Single();
        Assert.Contains(expected, code.Text);
        if (pick != null)
        {
            // Several files: the one text box follows the list.
            var list = dialog.GetVisualDescendants().OfType<ListBox>().Single();
            list.SelectedItem = list.ItemsSource!.Cast<CodeFile>().Single(file => file.Name == pick);
            await Dispatcher.UIThread.InvokeAsync(window.UpdateLayout, DispatcherPriority.Background);
            Assert.EndsWith(pick, dialog.Title);
            Assert.Contains("fn main", code.Text);
        }
        dialog!.GetVisualDescendants().OfType<Button>().Single(b => b.Content as string == button)
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        while (window.OwnedWindows.OfType<CodeDialog>().Any()) await Task.Delay(10, token);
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
                Button WorkFolderButton() => window.GetVisualDescendants().OfType<Button>().Single(b =>
                    b.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text == Language.Read("shell.sample.workpath")));
                // No run yet: the working directory does not exist and the button is disabled.
                var workFolder = WorkFolderButton();
                Assert.False(workFolder.IsEffectivelyEnabled);
                Assert.Null(ToolTip.GetTip(workFolder));
                await shell.RunCommand.ExecuteAsync(null);
                Assert.Equal("shell.sample.complete", page.Timeline.Last().Key);
                Assert.Contains("/Upgrade/Report", page.Log.Text);
                Assert.Contains(page.Timeline, item => item.Key == "core.standard-update.report" && item.Done);
                Assert.Equal(100, page.Percent);
                // The button now points at the directory the run worked in, which is still there.
                workFolder = WorkFolderButton();
                Assert.True(workFolder.IsEffectivelyEnabled);
                Assert.True(Directory.Exists((string?)ToolTip.GetTip(workFolder)));
                await ShowCodeDialog(window, Language.Read("shell.code.cancel"), timeout.Token, "class StandardUpdateSample");
                await ShowCodeDialog(window, Language.Read("shell.code.copy"), timeout.Token, "class StandardUpdateSample");
                await shell.ToggleServerCommand.ExecuteAsync(null);
                Assert.True(shell.MissingServer);
                Assert.False(run.IsEffectivelyEnabled);
                // A native sample lists its program and the updater beside the sample's own source.
                var native = shell.NavGroups.SelectMany(g => g.Pages).Single(p => p.Sample is RustSample);
                shell.Open(native);
                window.UpdateLayout();
                Assert.Contains(window.GetVisualDescendants().OfType<CheckBox>(),
                    c => c.IsEffectivelyVisible && c.Content as string == Language.Read("native.shared.cooperative"));
                await ShowCodeDialog(window, Language.Read("shell.code.cancel"), timeout.Token, "class RustSample",
                    "Native/Sources/rust/main.rs");
                var normal = shell.NavGroups.SelectMany(g => g.Pages).Single(p => p.Sample is NormalSample);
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
                foreach (var zipPage in shell.NavGroups.SelectMany(g => g.Pages).Where(p => p.Sample is ZipSample))
                {
                    shell.Open(zipPage);
                    window.UpdateLayout();
                    var zip = (ZipSample)zipPage.Sample;
                    Assert.True(shell.CanRun);
                    Assert.True(window.GetVisualDescendants().OfType<ZipForm>().Single().IsEffectivelyVisible);
                    var results = window.GetVisualDescendants().OfType<ZipPanel>().Single();
                    Assert.True(results.IsEffectivelyVisible);
                    foreach (var language in new[] { 0, 1 })
                    {
                        shell.Preferences.LanguageIndex = language;
                        shell.Preferences.ThemeIndex = language + 1;
                        window.UpdateLayout();
                        Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(),
                            b => b.IsEffectivelyVisible && b.Text == Language.Read(zip.Native ? "zip.flow.native" : "zip.flow.degraded"));
                    }
                    var running = shell.RunCommand.ExecuteAsync(null);
                    if (zip is EncryptionSample)
                    {
                        while (!running.IsCompleted && !window.OwnedWindows.Any()) await Task.Delay(10, timeout.Token);
                        var dialog = Assert.Single(window.OwnedWindows);
                        dialog.UpdateLayout();
                        var input = dialog.GetVisualDescendants().OfType<TextBox>().Single(t => t.PasswordChar == '●');
                        input.Text = zip.DemoPassword;
                        dialog.Close(Ursa.Controls.DialogResult.OK);
                    }
                    await running;
                    await Dispatcher.UIThread.InvokeAsync(window.UpdateLayout, DispatcherPriority.Background);
                    Assert.True(zipPage.Timeline.Last().Key == "shell.sample.complete", zipPage.Log.Text);
                    if (zip is SpecialSample) Assert.Equal(4, results.GetVisualDescendants().OfType<Expander>().Count());
                    if (zip is MatrixSample)
                    {
                        var bars = results.GetVisualDescendants().OfType<ProgressBar>().Where(b => b.IsEffectivelyVisible).ToArray();
                        Assert.Equal(2 * zip.Output.Measurements.Length, bars.Length);
                        Assert.Contains(bars, b => b.Value > 0 && b.Value < b.Maximum);
                    }
                    if (zip is BrowserSample)
                    {
                        Assert.Contains(results.GetVisualDescendants().OfType<TextBlock>(),
                            b => b.IsEffectivelyVisible && b.Text == Language.Read("zip.browser.rejected"));
                        var previews = results.GetVisualDescendants().OfType<Button>()
                            .Where(b => b.IsEffectivelyVisible && b.DataContext is ZipEntry).ToArray();
                        var entries = zip.Output.Entries.Where(e => e.CanPreview).ToArray();
                        Assert.Equal(entries, previews.Select(b => Assert.IsType<ZipEntry>(b.DataContext)));

                        void Press(PhysicalKey key)
                        {
                            window.KeyPressQwerty(key, RawInputModifiers.None);
                            window.KeyReleaseQwerty(key, RawInputModifiers.None);
                        }

                        async Task VerifyPreview(int index, PhysicalKey key)
                        {
                            Assert.True(previews[index].IsFocused);
                            Assert.Equal(Language.Read("zip.browser.preview"), previews[index].Content);
                            var previousPreview = zip.Output.Preview;
                            Press(key);
                            while (zip.Output.Preview == previousPreview && zip.Output.Error.Length == 0)
                                await Task.Delay(10, timeout.Token);
                            Assert.Empty(zip.Output.Error);
                            Assert.StartsWith(entries[index].Entry.FullName + "\n", zip.Output.Preview);
                        }

                        Assert.True(previews[0].Focus());
                        await VerifyPreview(0, PhysicalKey.Enter);
                        Press(PhysicalKey.Tab);
                        await VerifyPreview(1, PhysicalKey.Space);
                    }
                    if (zip is EncryptionSample)
                    {
                        var retry = shell.RunCommand.ExecuteAsync(null);
                        while (!retry.IsCompleted && !window.OwnedWindows.Any()) await Task.Delay(10, timeout.Token);
                        Assert.Single(window.OwnedWindows);
                        shell.RunCommand.Cancel();
                        await retry.WaitAsync(timeout.Token);
                        Assert.Empty(window.OwnedWindows);
                        Assert.Equal("shell.sample.cancelled", zipPage.Timeline.Last().Key);
                    }
                }
                var driverPage = shell.NavGroups.SelectMany(g => g.Pages).Single(p => p.Sample is PipelineSample);
                shell.Open(driverPage);
                window.UpdateLayout();
                var pipeline = (PipelineSample)driverPage.Sample;
                Assert.True(shell.CanRun);
                var driverForm = window.GetVisualDescendants().OfType<DriverForm>().Single();
                var driverPanel = window.GetVisualDescendants().OfType<DriverPanel>().Single();
                Assert.True(driverForm.IsEffectivelyVisible);
                Assert.True(driverPanel.IsEffectivelyVisible);
                var scenarios = driverForm.GetVisualDescendants().OfType<ComboBox>().Single();
                Assert.Equal(pipeline.Options.Choices, scenarios.ItemsSource!);
                var supported = pipeline.Output.Environment.Supported;
                foreach (var language in new[] { 0, 1 })
                {
                    shell.Preferences.LanguageIndex = language;
                    shell.Preferences.ThemeIndex = language + 1;
                    window.UpdateLayout();
                    Assert.Contains(driverForm.GetVisualDescendants().OfType<TextBlock>(), b => b.IsEffectivelyVisible &&
                        b.Text == Language.Read($"drivelution.pipeline.case.{pipeline.Options.Scenario.Id}.info"));
                    Assert.Equal(!supported, driverPanel.GetVisualDescendants().OfType<TextBlock>().Any(b => b.IsEffectivelyVisible &&
                        b.Text == Language.Read("drivelution.shared.unsupported")));
                }
                if (supported)
                {
                    await shell.RunCommand.ExecuteAsync(null);
                    await Dispatcher.UIThread.InvokeAsync(window.UpdateLayout, DispatcherPriority.Background);
                    Assert.True(driverPage.Timeline.Last().Key == "shell.sample.complete", driverPage.Log.Text);
                    Assert.Contains(driverPage.Timeline, t => t.Key == "drivelution.pipeline.step" && t.Detail == "Install");
                    var windows = OperatingSystem.IsWindows();
                    AssertVisible(driverPanel, "Succeeded");
                    foreach (var key in new[] { "drivelution.shared.simulated", "drivelution.shared.commands", "drivelution.shared.backup", "drivelution.shared.steplogs" })
                        AssertVisible(driverPanel, Language.Read(key));
                    // The page lists the arguments the library built for the install command.
                    Assert.Contains(driverPanel.GetVisualDescendants().OfType<SelectableTextBlock>(), b => b.IsEffectivelyVisible &&
                        b.Text == pipeline.Output.Commands.Single(c => c.Text.Contains(windows ? "/add-driver " : "dpkg -i ")).Text);
                    // The scenario box drives the sample: the dry run reports another status and records nothing.
                    scenarios.SelectedItem = pipeline.Options.Choices.Single(s => s.Id == DriverScenario.DryRun);
                    window.UpdateLayout();
                    Assert.Equal(DriverScenario.DryRun, pipeline.Options.Scenario.Id);
                    await shell.RunCommand.ExecuteAsync(null);
                    await Dispatcher.UIThread.InvokeAsync(window.UpdateLayout, DispatcherPriority.Background);
                    Assert.True(driverPage.Timeline.Last().Key == "shell.sample.complete", driverPage.Log.Text);
                    Assert.Equal(UpdateStatus.DryRunCompleted, pipeline.Output.Result!.Result.Status);
                    Assert.Empty(pipeline.Output.Commands);
                    Assert.Null(pipeline.Output.Backup);
                    AssertVisible(driverPanel, "DryRunCompleted");
                    Assert.DoesNotContain(driverPanel.GetVisualDescendants().OfType<TextBlock>(), b => b.IsEffectivelyVisible &&
                        b.Text == Language.Read("drivelution.shared.commands"));
                }
                shell.Open(shell.NavGroups.SelectMany(g => g.Pages).First(p => !p.Sample.RequiresServer));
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
                shell.Open(shell.NavGroups.SelectMany(g => g.Pages).Single(p => p.Sample.Key == "core.resume"));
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
