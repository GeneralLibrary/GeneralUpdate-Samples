using System.Text;
using System.Text.RegularExpressions;
using GeneralUpdate.Drivelution.Abstractions;
using GeneralUpdate.Drivelution.Abstractions.Configuration;
using GeneralUpdate.Drivelution.Core.Execution;
using GeneralUpdate.Drivelution.Linux.Implementation;
using GeneralUpdate.Drivelution.Windows.Implementation;
using ServerSample;

namespace Center.Samples.Drivelution;

public sealed record DriverCommand(string File, string Arguments, int ExitCode)
{
    public string Text => $"{File} {Arguments}".TrimEnd();
    public bool Succeeded => ExitCode == 0;
}

// Stands in for the system tools Drivelution calls: pnputil on Windows, dpkg on Linux. Nothing is
// executed. Each call is recorded with the arguments the library built and answered from an
// in-memory driver store that the scripted commands update.
internal sealed partial class ScriptedSystem : ICommandRunner
{
    private sealed record Stored(string Published, string Original, string Version, string HardwareId, string Directory);

    // A connected device reports its problem code once a package other than the baseline one drives it.
    internal sealed record Device(string? Baseline, int? Problem);

    private const string Header = "Microsoft PnP Utility\n";
    private readonly object _gate = new();
    private readonly List<Stored> _store = [];
    private readonly List<DriverCommand> _commands = [];
    private int _next = 42;

    public string Platform => OperatingSystem.IsWindows() ? "Windows" : "Linux";
    public TimeSpan Delay { get; set; } = TimeSpan.FromMilliseconds(120);
    // Exit code of an install (pnputil /add-driver or dpkg -i); 3010 from pnputil asks for a restart.
    public Func<string, int>? InstallExitCode { get; set; }
    // An install that never answers, until the pipeline's timeout or the caller cancels it.
    public bool HangOnInstall { get; set; }
    public Dictionary<string, Device> Devices { get; } = new(StringComparer.OrdinalIgnoreCase);
    public event Action<DriverCommand>? Executed;

    public DriverCommand[] Commands
    {
        get { lock (_gate) return [.. _commands]; }
    }

    // The platform updater with its validator and backup, wired the way GeneralDrivelution.Create does it.
    public IGeneralDrivelution CreateUpdater(DrivelutionOptions options)
    {
        if (OperatingSystem.IsWindows())
            return new WindowsGeneralDrivelution(new WindowsDriverValidator(), new WindowsDriverBackup(), this, options);
        if (OperatingSystem.IsLinux())
            return new LinuxGeneralDrivelution(new LinuxDriverValidator(this, options), new LinuxDriverBackup(), this, options);
        throw new PlatformNotSupportedException();
    }

    // Puts a package in the store as if an earlier release had been installed and published as oemNN.inf.
    public void Seed(string driverFile)
    {
        lock (_gate)
            _store.Add(new($"oem{_next++}.inf", Path.GetFileName(driverFile), DriverVer(driverFile, 2),
                HardwareId(driverFile), Path.GetDirectoryName(driverFile)!));
    }

    public void Connect(string hardwareId, int? problem = null)
    {
        lock (_gate) Devices[hardwareId] = new(Driver(hardwareId)?.Version, problem);
    }

    public async Task<CommandResult> RunAsync(string command, string[] arguments,
        CancellationToken cancellationToken = default, TimeSpan? timeout = null)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var hanging = HangOnInstall && arguments is [var option, ..] && (command, option) is ("pnputil.exe", "/add-driver") or ("dpkg", "-i");
        try { await Task.Delay(hanging ? Timeout.InfiniteTimeSpan : Delay, cancellationToken); }
        catch (OperationCanceledException) { Record(command, arguments, -1); throw; }
        var result = Answer(command, arguments);
        Record(command, arguments, result.ExitCode);
        return result;
    }

    public async Task<CommandResult> RunOrThrowAsync(string command, string[] arguments,
        CancellationToken cancellationToken = default, TimeSpan? timeout = null)
    {
        var result = await RunAsync(command, arguments, cancellationToken, timeout);
        if (!result.Success)
            throw new CommandExecutionException(command, result.ExitCode, result.StandardOutput, result.StandardError);
        return result;
    }

    private CommandResult Answer(string command, string[] arguments)
    {
        lock (_gate)
        {
            return command switch
            {
                "pnputil.exe" => Pnputil(arguments),
                "dpkg" => Dpkg(arguments),
                "dpkg-deb" => Ok(arguments is ["-f", var file, "Package"] ? PackageName(file) : ""),
                "lsmod" => Ok("Module                  Size  Used by\n"),
                _ => Ok("")
            };
        }
    }

    private CommandResult Pnputil(string[] arguments)
    {
        switch (arguments[0])
        {
            case "/add-driver":
                var file = arguments[1];
                var code = InstallExitCode?.Invoke(Path.GetFileName(file)) ?? 0;
                if (code is not (0 or 3010)) return Fail(code, "Access is denied.");
                var added = new Stored($"oem{_next++}.inf", Path.GetFileName(file), DriverVer(file, 2),
                    HardwareId(file), Path.GetDirectoryName(file)!);
                _store.Add(added);
                return new() { ExitCode = code, StandardOutput = $"{Header}\nDriver Package added successfully.\nPublished Name:     {added.Published}\n" };
            case "/export-driver":
                var exported = _store.FirstOrDefault(p => p.Published.Equals(arguments[1], StringComparison.OrdinalIgnoreCase));
                if (exported == null) return Fail(259, "No driver(s) found.");
                // An export keeps the package's original file names.
                DemoAssets.CopyDirectory(exported.Directory, arguments[2]);
                return Ok($"{Header}\nDriver package exported successfully.\n");
            case "/delete-driver":
                return _store.RemoveAll(p => p.Published.Equals(arguments[1], StringComparison.OrdinalIgnoreCase)) == 0
                    ? Fail(259, "No driver(s) found.")
                    : Ok($"{Header}\nDriver package deleted successfully.\n");
        }

        var text = new StringBuilder(Header);
        if (arguments[0] == "/enum-drivers")
        {
            foreach (var package in _store)
                text.Append($"\nPublished Name:     {package.Published}\nOriginal Name:      {package.Original}\nProvider Name:      GeneralUpdate Samples\n" +
                    $"Class Name:         System\nDriver Version:     01/15/2026 {package.Version}\nSigner Name:        GeneralUpdate Samples\n");
        }
        else if (arguments[0] == "/enum-devices")
        {
            foreach (var (hardwareId, device) in Devices)
            {
                var bound = Driver(hardwareId);
                int? problem = device.Problem is { } reported && bound != null && bound.Version != device.Baseline ? reported : null;
                text.Append($"\nInstance ID:                {hardwareId}\\5&1234ABCD&0&1\nDevice Description:         GeneralUpdate sample device\n" +
                    $"Class Name:                 System\nDriver Name:                {bound?.Published}\nStatus:                     {(problem == null ? "Started" : "Error")}\n");
                if (problem != null) text.Append($"Problem Code:               {problem}\n");
            }
        }
        return Ok(text.ToString());
    }

    private CommandResult Dpkg(string[] arguments)
    {
        switch (arguments[0])
        {
            case "-i":
                var file = arguments[1];
                var code = InstallExitCode?.Invoke(Path.GetFileName(file)) ?? 0;
                if (code != 0) return Fail(code, "dependency problems - leaving unconfigured");
                var name = PackageName(file);
                _store.Add(new(name, name, Path.GetFileNameWithoutExtension(file).Split('_')[1], "", Path.GetDirectoryName(file)!));
                return Ok($"Setting up {name} ...\n");
            case "-r":
                _store.RemoveAll(p => p.Published.Equals(arguments[1], StringComparison.OrdinalIgnoreCase));
                return Ok("");
        }
        return Ok("");
    }

    // The newest package for a hardware ID, which is the one a connected device binds to.
    private Stored? Driver(string hardwareId) =>
        _store.LastOrDefault(p => p.HardwareId.Equals(hardwareId, StringComparison.OrdinalIgnoreCase));

    // Listeners run one at a time: a parallel batch reports its commands from several updates at once.
    private void Record(string command, string[] arguments, int exitCode)
    {
        lock (_gate)
        {
            var item = new DriverCommand(command, string.Join(' ', arguments), exitCode);
            _commands.Add(item);
            Executed?.Invoke(item);
        }
    }

    private static string PackageName(string package) => Path.GetFileNameWithoutExtension(package).Split('_')[0];

    private static CommandResult Ok(string output) => new() { StandardOutput = output };

    private static CommandResult Fail(int exitCode, string error) => new() { ExitCode = exitCode, StandardOutput = Header, StandardError = error };

    [GeneratedRegex(@"(?m)^DriverVer\s*=\s*([^,\r\n]+?)(?:,([^\r\n]+))?\r?$")]
    private static partial Regex DriverVerPattern();

    [GeneratedRegex(@"(?m)^HardwareId\s*=\s*([^,\r\n]+?)\r?$")]
    private static partial Regex HardwareIdPattern();

    // INF values the store renders: DriverVer holds "MM/DD/YYYY,version".
    private static string DriverVer(string inf, int group)
    {
        var match = DriverVerPattern().Match(File.ReadAllText(inf));
        return match.Success ? match.Groups[group].Value.Trim() : "";
    }

    private static string HardwareId(string inf)
    {
        var match = HardwareIdPattern().Match(File.ReadAllText(inf));
        return match.Success ? match.Groups[1].Value.Trim() : "";
    }
}
