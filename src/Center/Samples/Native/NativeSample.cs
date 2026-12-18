using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using GeneralUpdate.Core.Configuration;
using ServerSample;
using UpdaterUpgrade;

namespace Center.Samples.Native;

// What one language ships for a release: the executable and, for C++, the library beside it.
public sealed record NativeApp(string Id, string Name, string[] Libraries)
{
    private static readonly string Exe = OperatingSystem.IsWindows() ? ".exe" : "";
    public string FileName => Name + Exe;
    public string Client => "Client" + Exe;
    public string Upgrade => "Upgrade" + Exe;
    public string StopFile => MainProgramHooks.StopFile;
    public static readonly NativeApp Rust = new("rust", "rust-app", []);
    public static readonly NativeApp Go = new("go", "go-app", []);
    public static readonly NativeApp Cpp = new("cpp", "cpp-app", [OperatingSystem.IsWindows() ? "cpp-core.dll" : "libcpp-core.so"]);
    public static readonly NativeApp[] All = [Rust, Go, Cpp];
}

/// <summary>A Rust release is one executable that needs nothing beside it.</summary>
[SampleCode("Native/NativeSample.cs", "Native/Sources/rust/main.rs")]
public sealed class RustSample() : NativeSample(NativeApp.Rust);

/// <summary>Go ships one static executable as well; starting the updater is the same three lines.</summary>
[SampleCode("Native/NativeSample.cs", "Native/Sources/go/main.go", "Native/Sources/go/updater_windows.go",
    "Native/Sources/go/updater_other.go")]
public sealed class GoSample() : NativeSample(NativeApp.Go);

/// <summary>An executable with a dynamic library: both files are replaced in one upgrade.</summary>
[SampleCode("Native/NativeSample.cs", "Native/Sources/cpp/main.cpp", "Native/Sources/cpp/core/core.cpp",
    "Native/Sources/cpp/core/core.h")]
public sealed class CppSample() : NativeSample(NativeApp.Cpp);

// Neither side links against the other. The program starts update/Client(.exe) itself; the Client
// downloads the release and starts update/Upgrade(.exe), which replaces the files like any others.
// Core never stops a running host, so the sample programs cooperate through one file: the Upgrade
// process creates generalupdate.stop in the installation directory and waits until the program exits.
// Partial: the regex generator completes a method of the nested class.
public abstract partial class NativeSample(NativeApp app) : ISample
{
    // What "View code" lists after the sample and the program: the two updater processes.
    private static readonly string[] UpdaterSources =
    [
        "Native/Updater/Client/Options.cs", "Native/Updater/Client/Program.cs", "Native/Updater/Upgrade/Program.cs",
        "Native/Updater/Upgrade/MainProgram.cs", "Native/Updater/Upgrade/MainProgramHooks.cs"
    ];

    public string Id => app.Id;
    public int Order => Array.IndexOf(NativeApp.All, app) + 1;
    public Category Category => Category.Native;
    public Version MinimumLibraryVersion => new(11, 0);
    public bool RequiresServer => true;
    public string? SwitchKey => "native.shared.cooperative";
    public string? ParameterKey => null;
    public IReadOnlyList<string> RelatedSources => UpdaterSources;

    public async Task ExecuteAsync(SampleContext context)
    {
        var token = context.Token;
        var from = context.Assets.V1.Version;
        var to = context.Assets.V2.Version;
        if (!context.Assets.Native.ContainsKey(app.Id)) throw new InvalidOperationException(Language.Read("native.shared.missing"));
        var install = Directory.CreateDirectory(Path.Combine(context.WorkPath, $"native-{app.Id}")).FullName;
        // The server keeps the reports of earlier runs and stores a new instance for every report:
        // one that arrived during this run is not in this snapshot.
        var earlier = context.Reports.ToDictionary(pair => pair.Key, pair => pair.Value);
        try
        {
            var main = Deploy(context, app, install, from);
            Show(context, "native.shared.inspect", 6, string.Join(" · ", new[] { app.FileName }.Concat(app.Libraries)
                .Select(file => $"{file} · {new FileInfo(Path.Combine(install, file)).Length:N0} B")) + $" · {await ReadVersion(main, token)}");

            var relay = new Relay(context, app, from, to);
            using var process = Start(context, app, install, main);
            // Everything the chain prints arrives on this pipe: the program, Client, Upgrade and Core's trace in both.
            async Task Pump(StreamReader reader)
            {
                try
                {
                    while (await reader.ReadLineAsync(token) is { } line) relay.Read(line);
                }
                catch (Exception error) when (error is IOException or OperationCanceledException) { }
            }
            var pipes = Task.WhenAll(Pump(process.StandardOutput), Pump(process.StandardError));
            // Upgrade reports "done" once it started the new version, or "failed" with the reason.
            string? failure;
            try { failure = await relay.Finished.Task.WaitAsync(TimeSpan.FromSeconds(60), token); }
            catch (TimeoutException) { throw new TimeoutException(Language.Read("native.shared.timeout")); }
            token.ThrowIfCancellationRequested();
            if (failure != null) throw new InvalidOperationException(failure);

            // The new version inherits the pipe and keeps it open until it exits, so the pipe is drained last.
            var located = MainProgram.Locate(install);
            var started = MainProgram.Find(located);
            for (var attempt = 0; started.Count == 0 && attempt < 100; attempt++)
            {
                await Task.Delay(100, token);
                started = MainProgram.Find(located);
            }
            if (started.Count == 0) throw new InvalidOperationException(Language.Read("native.shared.notRunning"));
            await Task.Delay(300, token);
            Show(context, "native.shared.restarted", 94, relay.Restarted ?? $"{app.FileName} · PID {Ids(started)}");

            Show(context, "native.shared.verify", 97);
            foreach (var file in new[] { app.FileName }.Concat(app.Libraries))
                context.VerifyFile(Path.Combine(install, file), Path.Combine(DemoAssets.NativePublished(app.Id, to), file));
            // Nothing of the old version or of the upgrade is left beside them.
            var expected = new[] { ManifestInfo.FileName, app.FileName }.Concat(app.Libraries).Order(StringComparer.Ordinal);
            if (!Directory.EnumerateFiles(install).Select(Path.GetFileName).Order(StringComparer.Ordinal).SequenceEqual(expected))
                throw new InvalidDataException(install);
            if (ManifestInfo.Load(Path.Combine(install, ManifestInfo.FileName))?.ClientVersion != to)
                throw new InvalidDataException(ManifestInfo.FileName);
            var version = await ReadVersion(main, token);
            if (version != $"{app.Name} {to}") throw new InvalidDataException(version ?? main);
                // This run's record, a success, and stored after the run began.
                if (relay.RecordId is not { } recordId || !context.Reports.TryGetValue(recordId, out var report) ||
                    report.Status != 2 || earlier.TryGetValue(recordId, out var stale) && ReferenceEquals(stale, report))
                    throw new InvalidOperationException(Language.Read("native.shared.report"));

            Show(context, "native.shared.finish", 99, $"{app.StopFile} · PID {Ids(started)}");
            await File.WriteAllTextAsync(Path.Combine(install, app.StopFile), string.Empty, token);
            foreach (var newVersion in started)
            {
                try { await newVersion.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(10), token); }
                catch (TimeoutException) { newVersion.Kill(entireProcessTree: true); }
            }
            // The pipe closes once the last process of the chain has ended.
            try { await pipes.WaitAsync(TimeSpan.FromSeconds(10), token); }
            catch (TimeoutException) { }
            foreach (var newVersion in started) newVersion.Dispose();
        }
        // The same path for Stop and for failure: no process of the chain may outlive the sample.
        finally { await RemoveAsync(app, install); }
    }

    // What an installer puts on disk: the program's files, the manifest and the updater in a subdirectory.
    private static string Deploy(SampleContext context, NativeApp app, string install, string version)
    {
        Show(context, "native.shared.prepare", 2);
        DemoAssets.CopyDirectory(DemoAssets.NativePublished(app.Id, version), install);
        new ManifestInfo
        {
            MainAppName = app.FileName, ClientVersion = version, UpgradeClientVersion = version,
            UpdateAppName = app.Upgrade, UpdatePath = "update", ProductId = app.Id
        }.Save(Path.Combine(install, ManifestInfo.FileName));
        // Updater\ is the build output of src/Updater, packed beside the sample center.
        var update = Path.Combine(install, "update");
        DemoAssets.CopyDirectory(Path.Combine(AppContext.BaseDirectory, "Updater"), update);
        var main = Path.Combine(install, app.FileName);
        foreach (var file in new[] { main, Path.Combine(update, app.Client), Path.Combine(update, app.Upgrade) })
        {
            if (!File.Exists(file)) throw new FileNotFoundException(Language.Read("native.shared.missing"), file);
            Executable(file);
        }
        return main;
    }

    private static Process Start(SampleContext context, NativeApp app, string install, string main)
    {
        var start = new ProcessStartInfo(main)
        {
            WorkingDirectory = install, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
        };
        start.ArgumentList.Add("--check-update");
        if (!context.Enabled) start.ArgumentList.Add("--ignore-stop");
        // The program starts the updater without arguments: the variables are set once for its process tree.
        start.Environment["GENERALUPDATE_UPDATEURL"] = context.ServerAddress + "/Upgrade/Verification";
        start.Environment["GENERALUPDATE_REPORTURL"] = context.ServerAddress + "/Upgrade/Report";
        start.Environment["GENERALUPDATE_APPKEY"] = "sample";
        context.Token.ThrowIfCancellationRequested();
        var process = Process.Start(start)!;
        Show(context, "native.shared.start", 10, $"--check-update · PID {process.Id}");
        return process;
    }

    // The program prints "<name> <version>" and ends.
    private static async Task<string?> ReadVersion(string program, CancellationToken token)
    {
        var start = new ProcessStartInfo(program) { UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true };
        start.ArgumentList.Add("--version");
        using var process = Process.Start(start)!;
        var line = await process.StandardOutput.ReadLineAsync(token);
        await process.WaitForExitAsync(token);
        return line;
    }

    // A checkout or an archive does not keep the permission bit of an executable.
    private static void Executable(string file)
    {
        if (OperatingSystem.IsWindows()) return;
        File.SetUnixFileMode(file, File.GetUnixFileMode(file) |
            UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute);
    }

    private static void Show(SampleContext context, string key, double percent, string? detail = null)
    {
        context.Token.ThrowIfCancellationRequested();
        context.Steps.Report(new(key, percent, Detail: detail));
    }

    private static string Ids(IEnumerable<Process> processes) => string.Join(' ', processes.Select(process => process.Id));

    // The program of either version and the two updater processes, matched by their path so that another
    // copy of the program is never touched.
    // The program of either version and the two updater processes, matched by their path so that
    // another copy of the program is never touched. The launchers are listed first: a new version
    // can only appear while Upgrade runs, and until it has exec'd it is still listed under
    // Upgrade's own name.
    private static List<Process> Running(NativeApp app, string install)
    {
        var prefix = Path.TrimEndingDirectorySeparator(install) + Path.DirectorySeparatorChar;
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        List<Process> running = [];
        foreach (var name in new[] { "Upgrade", "Client", app.Name })
            foreach (var process in Process.GetProcessesByName(name))
            {
                try
                {
                    var path = process.MainModule?.FileName;
                    if (path != null && path.StartsWith(prefix, comparison) && !process.HasExited) running.Add(process);
                    else process.Dispose();
                }
                // Exited meanwhile, or started by another account.
                catch (Exception error) when (error is Win32Exception or InvalidOperationException) { process.Dispose(); }
            }
        return running;
    }

    // Stops what still runs from the installation directory and deletes it. Also the path for
    // Stop. Every round that ended something is followed by another scan: Upgrade may have started
    // a new version between the scan that listed Upgrade and the moment Upgrade was ended. The
    // first round is confirmed by a second one even when it found nothing.
    private static async Task RemoveAsync(NativeApp app, string install)
    {
        for (var round = 0; ; round++)
        {
            var running = Running(app, install);
            // Confirmed empty, or something that refuses to end: the deletion reports the latter.
            if (running.Count == 0 && round > 0 || round == 8) break;
            foreach (var process in running)
            {
                try
                {
                    process.Kill(entireProcessTree: true);
                    await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(10));
                }
                catch (Exception error) when (error is Win32Exception or InvalidOperationException or TimeoutException) { }
                finally { process.Dispose(); }
            }
            await Task.Delay(100);
        }
        // Windows can retain a handle on a file of a process that just ended.
        for (var retry = 0; ; retry++)
        {
            try
            {
                Directory.Delete(install, true);
                return;
            }
            catch (IOException ex) when (OperatingSystem.IsWindows() && retry < 5 && (ex.HResult & 0xffff) is 32 or 145)
            {
                await Task.Delay(50 << retry);
            }
        }
    }

    // Turns the lines of the process chain into log entries and timeline steps.
    private sealed partial class Relay(SampleContext context, NativeApp app, string from, string to)
    {
        private readonly object _gate = new();
        private readonly Stopwatch _transfer = new();
        private int _chunks;
        private string? _size;
        private string? _restarted;

        // null: Upgrade reported "done"; otherwise the line that ended the chain early.
        public TaskCompletionSource<string?> Finished { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public string? Restarted => _restarted;

        /// <summary>The record the server gave this update; its reports are stored under this id.</summary>
        public int? RecordId { get; private set; }

        // Both pipes are read at once.
        public void Read(string line)
        {
            lock (_gate)
            {
                if (line.StartsWith("## client ", StringComparison.Ordinal)) Client(line[10..]);
                else if (line.StartsWith("## upgrade ", StringComparison.Ordinal)) Upgrade(line[11..]);
                else if (line.StartsWith('[')) Trace(line);
                else
                {
                    Log(line);
                    Program(line);
                }
            }
        }

        private void Client(string text)
        {
            var parts = text.Split(' ');
            switch (parts[0])
            {
                case "info" when parts.Length >= 5:
                    // info #1 2.0.0.0 169496 B <sha256>
                    RecordId = int.TryParse(parts[1].TrimStart('#'), NumberStyles.Integer, CultureInfo.InvariantCulture, out var recordId)
                        ? recordId : null;
                    Step("native.shared.client", 18, $"{parts[1]} · {parts[2]} · {Bytes(parts[3])} B");
                    break;
                case "progress" when parts.Length >= 3:
                    // progress 100 169496/169496 B Downloading
                    if (!int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var percent)) break;
                    var size = parts[2].Split('/');
                    if (++_chunks == 1)
                    {
                        _transfer.Restart();
                        // Repeated reports with the same detail leave one item in the timeline.
                        _size = size.Length > 1 && long.TryParse(size[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var total)
                            ? total.ToString("N0", CultureInfo.InvariantCulture) + " B" : null;
                    }
                    // One line per percent: the rate is known once the second one arrived.
                    double? rate = _chunks > 1 && long.TryParse(size[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var received)
                        ? received / _transfer.Elapsed.TotalSeconds : null;
                    context.Steps.Report(new("native.shared.download", 20 + Math.Clamp(percent, 0, 100) * 0.4, rate, _size));
                    break;
                case "staged":
                    // The package is downloaded and handed to Upgrade through Core's IPC file.
                    Step("native.shared.staged", 62, $"update{Path.DirectorySeparatorChar}{app.Upgrade}");
                    break;
                case "failed" or "latest":
                    Finish($"{app.Client}: {text}");
                    break;
            }
        }

        private void Upgrade(string text)
        {
            var parts = text.Split(' ');
            switch (parts[0])
            {
                case "wait" when parts.Length >= 3:
                    // wait rust-app.exe 9084, or "none" when the program has ended already
                    Step("native.shared.stop", 66, $"{app.StopFile} · {string.Join(' ', parts.Skip(2))}");
                    break;
                case "stopped" when parts.Length >= 4:
                    // stopped 9084=0:cooperative 51 ms
                    var ended = parts[1].Split('=', ':');
                    Step("native.shared.stopped", 72, ended.Length == 3
                        ? $"PID {ended[0]} · exit {ended[1]} · {ended[2]} · {parts[2]} ms" : text);
                    break;
                case "applied":
                    Step("native.shared.apply", 88, string.Join(' ', parts.Skip(1)));
                    break;
                case "launch":
                    Step("native.shared.relaunch", 92, string.Join(' ', parts.Skip(1)));
                    break;
                case "done":
                    Finish(null);
                    break;
                case "failed" or "nothing":
                    Finish($"{app.Upgrade}: {text}");
                    break;
            }
        }

        private void Trace(string line)
        {
            // "[time] [LEVEL] Method (Line N/A (…)): message": the method is compiler-generated noise.
            var match = Pattern().Match(line);
            if (!match.Success)
            {
                Log(line);
                return;
            }
            var level = match.Groups["level"].Value;
            if (level == "DEBUG" && !line.Contains("HttpDownloadExecutor", StringComparison.Ordinal)) return;
            var time = match.Groups["time"].Value;
            var message = match.Groups["message"].Value;
            Log($"{(time.Length > 11 ? time[11..] : time)} {level,-5} {message}");
            // Core's pipeline inside Upgrade, as for a .NET program.
            if (message.Contains("HashMiddleware", StringComparison.Ordinal) && message.Contains("passed", StringComparison.Ordinal))
                Step("native.shared.hash", 78, "HashMiddleware");
            else if (message.Contains("CompressMiddleware", StringComparison.Ordinal) && message.Contains("completed successfully", StringComparison.Ordinal))
                Step("native.shared.extract", 84, "CompressMiddleware");
        }

        private void Program(string line)
        {
            // "rust-app 2.0.0.0 pid=52500 language=rust": each version prints its banner as it starts.
            var parts = line.Split(' ');
            if (parts.Length < 2 || parts[0] != app.Name) return;
            if (parts[1] == from) Step("native.shared.running", 14, line);
            else if (parts[1] == to) _restarted = line;
        }

        private void Step(string key, double percent, string detail) => Show(context, key, percent, detail);

        private void Log(string line) => context.Log.Write(line);

        private void Finish(string? failure) => Finished.TrySetResult(failure);

        private static string Bytes(string text) =>
            long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var bytes) ? bytes.ToString("N0") : text;

        [GeneratedRegex(@"^\[(?<time>[^\]]+)\] \[(?<level>\w+)\] .*?: (?<message>.+)$", RegexOptions.CultureInvariant)]
        private static partial Regex Pattern();
    }
}
