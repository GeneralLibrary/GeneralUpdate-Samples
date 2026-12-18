using System.Collections.Concurrent;
using Center.Samples;
using Center.Samples.Drivelution;
using GeneralUpdate.Drivelution.Abstractions.Models;
using ServerSample;
using Xunit;
using Xunit.Abstractions;

namespace Tests;

// The Drivelution pages rehearse the update pipeline against a scripted ICommandRunner.
public sealed class DriverTests(ITestOutputHelper output) : ILogSink
{
    void ILogSink.Write(string message) => output.WriteLine(message);

    private static bool Supported => OperatingSystem.IsWindows() || OperatingSystem.IsLinux();

    private static async Task<(DemoAssets Assets, string Root, CancellationTokenSource Timeout)> PrepareAsync()
    {
        var root = Directory.CreateTempSubdirectory("driver-test-").FullName;
        var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(120));
        var assets = await DemoAssets.GenerateAsync(Path.Combine(root, "assets"), timeout.Token);
        return (assets, root, timeout);
    }

    private sealed class Recorder(List<string> log) : ILogSink
    {
        public void Write(string message) => log.Add(message);
    }

    private static SampleContext Context(DemoAssets assets, string root, string folder, CancellationToken token, bool enabled,
        IProgress<SampleStep> progress, ILogSink sink, string address = "", SampleServer? server = null) =>
        new(sink, progress, address, assets, Directory.CreateDirectory(Path.Combine(root, folder)).FullName,
            token, "", enabled, server?.Reports ?? new Dictionary<int, ReportRequest>());

    [Fact]
    public async Task PipelineRehearsesEveryOutcome()
    {
        if (!Supported) return;
        var (assets, root, timeout) = await PrepareAsync();
        try
        {
            var token = timeout.Token;
            var windows = OperatingSystem.IsWindows();
            var sample = new PipelineSample();
            foreach (var scenario in DriverOptions.Scenarios.Where(s => sample.Options.Choices.Contains(s)))
            {
                output.WriteLine($"== {scenario.Id}");
                sample.Options.Scenario = scenario;
                var steps = new List<SampleStep>();
                var log = new List<string>();
                await sample.ExecuteAsync(Context(assets, root, scenario.Id, token, false, new InlineProgress<SampleStep>(steps.Add), new Recorder(log)));
                var view = sample.Output;
                var result = view.Result!.Result;
                foreach (var line in result.StepLogs) output.WriteLine(line);
                foreach (var command in view.Commands) output.WriteLine($"{command.Text} -> {command.ExitCode}");
                var installs = view.Commands.Where(c => c.Text.Contains(windows ? "/add-driver " : "dpkg -i ")).ToArray();
                var removes = view.Commands.Where(c => c.Text.Contains(windows ? "/delete-driver " : "dpkg -r ")).ToArray();

                // The library's own trace reaches the sample log, named after the method it was written in.
                Assert.Contains(log, line => line.Contains("Starting driver update: generalupdatedemo"));
                if (scenario.Id is not (DriverScenario.DryRun or DriverScenario.Current))
                    Assert.Contains(log, line => line.Contains(windows ? "Installing Windows driver via PnPUtil" : "Installing Debian package"));
                Assert.Equal(scenario.Id is not (DriverScenario.DryRun or DriverScenario.Current), view.Backup != null);
                Assert.Equal(scenario.Id is not (DriverScenario.DryRun or DriverScenario.Current), steps.Any(s => s.Key == "drivelution.pipeline.step" && s.Detail == "Install"));
                Assert.Contains(steps, s => s.Key == "drivelution.pipeline.result" && s.Percent == 100);
                switch (scenario.Id)
                {
                    case DriverScenario.Install:
                        Assert.Equal(UpdateStatus.Succeeded, result.Status);
                        Assert.False(result.RestartRequired);
                        Assert.Equal(0, Assert.Single(installs).ExitCode);
                        Assert.Empty(removes);
                        break;
                    case DriverScenario.DryRun:
                        Assert.Equal(UpdateStatus.DryRunCompleted, result.Status);
                        Assert.True(result.IsDryRun);
                        Assert.Null(result.BackupPath);
                        Assert.Empty(view.Commands);
                        break;
                    case DriverScenario.Restart:
                        Assert.Equal(UpdateStatus.RestartRequired, result.Status);
                        Assert.True(result.RestartRequired);
                        Assert.Equal(3010, Assert.Single(installs).ExitCode);
                        Assert.Contains(log, line => line.Contains("RestartPromptCallback"));
                        break;
                    case DriverScenario.Upgrade:
                        // The seeded 1.0.0 is exported into the backup; RollbackAsync then removes 2.0.0 and re-adds the export.
                        Assert.Equal(UpdateStatus.Succeeded, result.Status);
                        Assert.Equal($"{assets.DriverV1.Version} → {assets.DriverV2.Version}", view.Result.Versions);
                        Assert.Equal(BackupManifest.SourceInstalled, view.Backup!.Manifest.Source);
                        Assert.Contains(view.Commands, c => c.Text.Contains("/export-driver "));
                        Assert.Equal("/delete-driver oem43.inf /force", Assert.Single(removes).Arguments);
                        Assert.Equal(2, installs.Length);
                        Assert.Contains(result.BackupPath!, installs[1].Arguments);
                        break;
                    case DriverScenario.Current:
                        Assert.Equal(UpdateStatus.Skipped, result.Status);
                        Assert.True(result.Success);
                        Assert.Equal(assets.DriverV2.Version, result.PreviousVersion);
                        Assert.Empty(installs);
                        break;
                    case DriverScenario.Device:
                        Assert.Equal(UpdateStatus.RolledBack, result.Status);
                        Assert.Equal("ERR_PIPELINE", result.Error!.Code);
                        Assert.Equal("/delete-driver oem43.inf /force", Assert.Single(removes).Arguments);
                        Assert.Contains(result.BackupPath!, installs[1].Arguments);
                        break;
                    case DriverScenario.Denied:
                        Assert.Equal(UpdateStatus.Failed, result.Status);
                        Assert.Equal(windows ? "ERR_INSTALL_RETRY" : "ERR_INSTALL", result.Error!.Code);
                        // Two retries on Windows; dpkg, its apt-get repair and dpkg again on Linux.
                        Assert.Equal(windows ? 3 : 2, installs.Length);
                        // The scenario scripts exit 5: access denied for pnputil, an unpackaged state for dpkg.
                        Assert.All(installs, c => Assert.Equal(5, c.ExitCode));
                        Assert.Equal(windows ? 0 : 1, removes.Length);
                        break;
                    case DriverScenario.Timeout:
                        Assert.Equal(UpdateStatus.Failed, result.Status);
                        Assert.Equal(ErrorType.Timeout, result.Error!.Type);
                        Assert.Equal(-1, Assert.Single(installs).ExitCode);
                        break;
                    default:
                        Assert.Fail(scenario.Id);
                        break;
                }
                if (scenario.Id is DriverScenario.Device or DriverScenario.Denied or DriverScenario.Timeout) Assert.True(result.RolledBack);
            }
        }
        finally { timeout.Dispose(); Directory.Delete(root, true); }
    }

    [Fact]
    public async Task IntactPackagePassesEveryGateAndDownloadResumesFromTheMirror()
    {
        if (!Supported) return;
        var (assets, root, timeout) = await PrepareAsync();
        var token = timeout.Token;
        try
        {
            await using var server = new SampleServer();
            var requests = new ConcurrentQueue<string>();
            server.Log += requests.Enqueue;
            await server.StartAsync(assets, token);

            var validate = new ValidateSample();
            await validate.ExecuteAsync(Context(assets, root, "validate", token, false, new InlineProgress<SampleStep>(_ => { }), this));
            // The intact file passes; trust, another OS and another architecture are still rejected.
            Assert.Equal([true, false, false, false, true], validate.Output.Verdicts.Select(v => v.Passed));
            Assert.EndsWith("DryRunCompleted", validate.Output.Verdicts[^1].Detail);

            var download = new DownloadSample();
            await download.ExecuteAsync(Context(assets, root, "download", token, false, new InlineProgress<SampleStep>(_ => { }), this, server.Address!, server));
            var file = Directory.GetFiles(Path.Combine(root, "download", "downloads")).Single();
            Assert.Equal(Path.GetFileName(assets.DriverV2.Path), Path.GetFileName(file));
            Assert.Equal(assets.DriverV2.Hash, SampleContext.Hash(file));
            Assert.Equal("", download.Output.Notice);
            // The primary transfer was cut off before any Range header; the mirror resumed it with a 206.
            var transfers = requests.Where(r => r.StartsWith("GET /File/Download/")).ToArray();
            Assert.Equal(2, transfers.Length);
            Assert.Contains("?interrupt=", transfers[0]);
            Assert.DoesNotContain("bytes=", transfers[0]);
            Assert.Contains("bytes=", transfers[1]);
            Assert.EndsWith("206", transfers[1]);
        }
        finally { timeout.Dispose(); Directory.Delete(root, true); }
    }

    [Fact]
    public async Task StoppingThePipelineRollsBackAndReportsCancelled()
    {
        if (!Supported) return;
        var (assets, root, timeout) = await PrepareAsync();
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(timeout.Token);
        try
        {
            var sample = new PipelineSample();
            var progress = new InlineProgress<SampleStep>(s => { if (s.Detail == "Install") stop.Cancel(); });
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                sample.ExecuteAsync(Context(assets, root, "cancel", stop.Token, false, progress, this)));
            var result = sample.Output.Result!.Result;
            Assert.Equal(UpdateStatus.Cancelled, result.Status);
            Assert.Equal(ErrorType.UserCancelled, result.Error!.Type);
            Assert.True(result.RolledBack);
        }
        finally { timeout.Dispose(); Directory.Delete(root, true); }
    }
}
