using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using GeneralUpdate.Bowl;

namespace Center.Samples.Bowl;

/// <summary>Embedded surveillance, not the supervisor in Bowl/docs/protocol-v1.md.</summary>
[SampleCode("Bowl/BowlSample.cs")]
public sealed class NormalSample() : BowlSample("normal", 1);

/// <summary>Explicit restore opt-in; see Bowl/docs/migration.md.</summary>
[SampleCode("Bowl/BowlSample.cs")]
public sealed class UpgradeSample() : BowlSample("upgrade", 2);

/// <summary>Compare the actual files produced by Bowl's platform strategy.</summary>
[SampleCode("Bowl/BowlSample.cs")]
public sealed class CompareSample() : BowlSample("compare", 3);

public abstract class BowlSample(string id, int order) : ISample
{
    public string Id => id;
    public int Order => order;
    public Category Category => Category.Bowl;
    public Version MinimumLibraryVersion => new(10, 5);
    public bool RequiresServer => false;
    public BowlOptions Options { get; } = new(id == "normal", id == "compare");
    public BowlOutput Output { get; } = new(id == "compare");
    object ISample.Options => Options;
    object ISample.Output => Output;

    public async Task ExecuteAsync(SampleContext context)
    {
        Output.Runs = [];
        var tools = Output.Tools = BowlTools.Probe();
        context.Step("bowl.normal.check", 1);
        if (tools.Unsupported) throw new PlatformNotSupportedException(Language.Read("bowl.normal.unsupported"));
        // The source checkout can include a machine-wide Linux installer. Never let a demo run it.
        if (tools.Linux && File.Exists(Path.Combine(AppContext.BaseDirectory, "Applications", "Linux", "install.sh")))
        {
            throw new InvalidOperationException(Language.Read("bowl.normal.installer"));
        }

        var timeout = BowlOptions.Number(Options.TimeoutMs, 100, 120_000);
        var command = Options.Behavior switch
        {
            0 => new[] { "--crash-after", BowlOptions.Number(Options.Seconds, 1, 60).ToString(CultureInfo.InvariantCulture) },
            1 => ["--exit-ok"],
            2 => ["--crash-exitcode", BowlOptions.Number(Options.ExitCode, 1, 255).ToString(CultureInfo.InvariantCulture)],
            _ => throw new ArgumentOutOfRangeException(nameof(Options.Behavior))
        };
        var types = Options.Compare ? Options.Types : [Options.Type];
        var upgrade = Id == "upgrade";
        var version = context.Assets.V2.Version;
        var token = context.Token;
        using var trace = new MonitorTrace(context.Log);
        foreach (var type in types)
        {
            token.ThrowIfCancellationRequested();
            var index = Output.Runs.Length;
            var run = new BowlRun(type);
            Output.Runs = [.. Output.Runs, run];
            void Step(string key, int percent, string? detail = null, bool highlight = false) =>
                context.Steps.Report(new(key, (index * 100d + percent) / types.Length, Detail: detail, Highlight: highlight));

            var install = Directory.CreateDirectory(Path.Combine(context.WorkPath, $"bowl-{Guid.NewGuid():N}")).FullName;
            try
            {
                var fail = Directory.CreateDirectory(Path.Combine(install, "fail", version)).FullName;
                var backup = Path.Combine(install, "backup", version);
                var marker = Path.Combine(install, "restored.txt");
                if (upgrade)
                {
                    Directory.CreateDirectory(backup);
                    File.WriteAllText(Path.Combine(backup, "restored.txt"), context.Assets.V1.Version);
                    Step("bowl.upgrade.backup", 5, backup);
                }

                await using var peer = new ControlledPeer(install, command);
                await peer.StartAsync(token);
                Step("bowl.normal.started", 10, $"{type} · PID {peer.Id}");
                var settings = new BowlContext
                {
                    ProcessNameOrId = peer.Id.ToString(CultureInfo.InvariantCulture),
                    TargetPath = install,
                    FailDirectory = fail,
                    BackupDirectory = backup,
                    DumpFileName = $"{version}_fail.dmp",
                    FailFileName = $"{version}_fail.json",
                    WorkModel = upgrade ? "Upgrade" : "Normal",
                    AutoRestore = upgrade,
                    ExtendedField = version,
                    TimeoutMs = timeout,
                    DumpType = type,
                    OnCrash = (info, _) =>
                    {
                        run.Crash = info;
                        return Task.CompletedTask;
                    }
                }.Normalize();
                void Observe()
                {
                    foreach (var path in Directory.EnumerateFiles(fail).Append(marker))
                    {
                        var file = new FileInfo(path);
                        if (!file.Exists || run.Files.Any(f => f.Name == file.Name)) continue;
                        run.Files = [.. run.Files, new(file.Name, file.Length, null)];
                        Step(path == marker ? "bowl.upgrade.marker" : "bowl.normal.artifact", 40 + run.Files.Length * 6, file.Name);
                    }
                }

                Step("bowl.normal.monitor", 20, $"{settings.WorkModel} · {type}");
                token.ThrowIfCancellationRequested();
                using var stop = CancellationTokenSource.CreateLinkedTokenSource(token);
                var monitoring = new BowlBootstrap().LaunchAsync(settings, stop.Token);
                try
                {
                    if (!monitoring.IsCompleted && !token.IsCancellationRequested)
                    {
                        await peer.ReleaseAsync();
                        Step("bowl.normal.released", 30, string.Join(' ', command));
                    }
                    while (!monitoring.IsCompleted)
                    {
                        Observe();
                        await Task.WhenAny(monitoring, Task.Delay(150));
                    }
                    run.Result = await monitoring;
                }
                catch (Win32Exception ex) when (tools.Windows && ex.NativeErrorCode is 2 or 3 &&
                                                !BowlTools.Probe().Available)
                {
                    Output.Tools = BowlTools.Probe();
                    Step("bowl.normal.degraded", 95, tools.Tool);
                    return;
                }
                finally
                {
                    if (!monitoring.IsCompleted)
                    {
                        stop.Cancel();
                        try { await monitoring; }
                        catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
                    }
                }
                token.ThrowIfCancellationRequested();
                var result = run.Result.Value;
                Observe();
                run.Files = Directory.GetFiles(fail).Append(marker).Where(File.Exists).Select(Evidence.Read).ToArray();
                if (result.DumpCaptured && result.DumpFilePath is { } dump)
                    run.DumpBytes = new FileInfo(dump).Length;
                if (run.Crash is { } info) Step("bowl.upgrade.callback", 85, info.ToString(), true);
                run.PeerExitCode = peer.ExitCode;
                Step("bowl.normal.result", 90, result.ToString());
                if (tools.Missing && result is { Success: false, ExitCode: -1, DumpCaptured: false })
                {
                    Step("bowl.normal.degraded", 95);
                    return;
                }
                if (result.Restored && File.ReadAllText(marker) != context.Assets.V1.Version)
                    throw new InvalidDataException(marker);
                if (upgrade && result.DumpCaptured && !result.Restored)
                    throw new InvalidOperationException(Language.Read("bowl.upgrade.failed"));
                if (result.DumpCaptured && (result.CrashReportPath == null ||
                    tools.Windows && !new[] { "driverInfo.txt", "systeminfo.txt", "systemlog.evtx" }
                        .All(name => run.Files.Any(file => file.Name == name && file.Bytes > 0))))
                    run.Notice = Language.Lookup("bowl.normal.partial");
                if (!result.DumpCaptured && (Options.FailFast || !result.Success))
                    run.Notice = Language.Lookup(type == DumpType.Heap && tools.Windows ? "bowl.compare.heap" :
                        result.ExitCode == -1 ? "bowl.normal.timeout" : "bowl.normal.noDump");
            }
            finally
            {
                // Windows can retain the child's working-directory handle briefly after exit.
                for (var retry = 0; ; retry++)
                {
                    try
                    {
                        Directory.Delete(install, true);
                        break;
                    }
                    catch (IOException ex) when (OperatingSystem.IsWindows() && retry < 5 && (ex.HResult & 0xffff) is 32 or 145)
                    {
                        await Task.Delay(50 << retry);
                    }
                }
                Step("bowl.normal.cleaned", 100);
            }
        }
    }

    private sealed class MonitorTrace : TraceListener
    {
        private readonly ILogSink _log;

        // Bowl 6603ae1 replaces all process-wide Trace listeners on first use.
        static MonitorTrace()
        {
            var listeners = Trace.Listeners.Cast<TraceListener>().ToArray();
            var flush = Trace.AutoFlush;
            GeneralTracer.Dispose();
            Trace.Listeners.AddRange(listeners);
            Trace.AutoFlush = flush;
        }

        public MonitorTrace(ILogSink log)
        {
            _log = log;
            Trace.Listeners.Add(this);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) Trace.Listeners.Remove(this);
            base.Dispose(disposing);
        }

        public override void Write(string? message) => WriteLine(message);
        public override void WriteLine(string? message)
        {
            if (message?.IndexOf("ProcessRunner", StringComparison.Ordinal) is >= 0 and var index)
                _log.Write(message[index..]);
        }
    }
}
