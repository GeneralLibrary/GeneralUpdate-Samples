using System.ComponentModel;
using System.Diagnostics;
using GeneralUpdate.Core;
using GeneralUpdate.Core.Hooks;

namespace UpdaterUpgrade;

/// <summary>
/// Core never stops the program it updates: a .NET host exits on its own after starting the
/// upgrade process. A Rust, Go or C++ program keeps running and, on Windows, keeps its files
/// locked, so the Upgrade process waits for it before touching the installation directory.
/// </summary>
public sealed class MainProgramHooks : IUpdateHooks
{
    /// <summary>
    /// Created in the installation directory. A cooperative program deletes the file and exits;
    /// replace this with the way your own program is told to shut down.
    /// </summary>
    public const string StopFile = "generalupdate.stop";
    public static readonly TimeSpan GracePeriod = TimeSpan.FromSeconds(5);

    /// <summary>Why the last update was cancelled; null when nothing stopped it.</summary>
    public static string? Error { get; private set; }

    /// <summary>
    /// Core got as far as applying every package. Core also stops quietly when the hook below
    /// fails or declines, so the absence of an exception is no proof of success.
    /// </summary>
    public static bool Applied { get; private set; }

    public async Task<bool> OnBeforeUpdateAsync(HookContext ctx)
    {
        try { return await StopProgramAsync(ctx); }
        catch (Exception error)
        {
            // Core logs an exception from a hook, cancels the update and tells nobody else.
            return Cancelled(error.Message);
        }
    }

    // Declines the update and leaves the reason where Program finds it.
    private static bool Cancelled(string reason)
    {
        Error = reason;
        Program.Say($"error {reason}");
        return false;
    }

    private static async Task<bool> StopProgramAsync(HookContext ctx)
    {
        var elapsed = Stopwatch.StartNew();
        var program = MainProgram.Locate(ctx.InstallPath);
        var running = MainProgram.Find(program);
        Program.Say(running.Count == 0 ? $"wait {program} none" : $"wait {program} {Ids(running)}");
        if (running.Count == 0) return true;

        // A process found by name has no handle yet; hold one to read its exit code after it ends.
        foreach (var process in running) _ = process.SafeHandle;

        var exits = new Dictionary<int, string>();
        var stopFile = Path.Combine(ctx.InstallPath, StopFile);
        await File.WriteAllTextAsync(stopFile, string.Empty);
        foreach (var process in await WhenExited(running, GracePeriod)) exits[process.Id] = "cooperative";
        // Windowed programs get a close message; whatever is still there is terminated.
        foreach (var process in running.Where(process => !exits.ContainsKey(process.Id)))
            await GracefulExit.ShutdownAsync(process, (int)GracePeriod.TotalMilliseconds);
        foreach (var process in await WhenExited(running, GracePeriod))
            exits.TryAdd(process.Id, "forced");
        File.Delete(stopFile);

        Program.Say($"stopped {string.Join(' ', running.Select(process =>
            $"{process.Id}={ExitCode(process)}:{exits.GetValueOrDefault(process.Id, "running")}"))} {elapsed.ElapsedMilliseconds} ms");
        var stuck = running.Where(process => !exits.ContainsKey(process.Id)).ToArray();
        return stuck.Length == 0 || Cancelled($"{program} is still running (pid {Ids(stuck)}).");
    }

    public Task OnAfterUpdateAsync(HookContext ctx)
    {
        Applied = true;
        Program.Say($"applied {ctx.TargetVersion}");
        return Task.CompletedTask;
    }

    public Task OnBeforeStartAppAsync(HookContext ctx)
    {
        var program = MainProgram.Locate(ctx.InstallPath);
        if (!OperatingSystem.IsWindows())
        {
            // Core starts the program with Process.Start; extracted files need the bit back first.
            var mode = File.GetUnixFileMode(program.Path);
            File.SetUnixFileMode(program.Path, mode | UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute);
        }
        Program.Say($"launch {program}");
        return Task.CompletedTask;
    }

    public Task OnDownloadCompletedAsync(DownloadContext ctx) => Task.CompletedTask;

    public Task OnUpdateErrorAsync(HookContext ctx, Exception ex)
    {
        Program.Say($"error {ex.Message}");
        return Task.CompletedTask;
    }

    private static string Ids(IEnumerable<Process> processes) => string.Join(' ', processes.Select(process => process.Id));

    private static int ExitCode(Process process)
    {
        try { return process.ExitCode; }
        catch (Exception error) when (error is InvalidOperationException or Win32Exception) { return -1; }
    }

    // The processes of the batch that exited within the time given.
    private static async Task<List<Process>> WhenExited(IEnumerable<Process> processes, TimeSpan timeout)
    {
        var waiting = processes.Where(process => !process.HasExited).ToArray();
        if (waiting.Length == 0) return [.. processes];
        try { await Task.WhenAll(waiting.Select(process => process.WaitForExitAsync())).WaitAsync(timeout); }
        catch (TimeoutException) { }
        return [.. processes.Where(process => process.HasExited)];
    }
}
