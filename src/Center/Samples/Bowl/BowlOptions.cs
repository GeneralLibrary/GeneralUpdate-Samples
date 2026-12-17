using System.Runtime.InteropServices;
using CommunityToolkit.Mvvm.ComponentModel;
using GeneralUpdate.Bowl;

namespace Center.Samples.Bowl;

public sealed partial class BowlOptions(bool normal, bool compare) : ObservableObject
{
    public Language Text => Language.Instance;
    public bool Normal => normal;
    public bool Compare => compare;
    public DumpType[] Types { get; } = Enum.GetValues<DumpType>();
    public DumpType Type { get; set; } = DumpType.Mini;
    public decimal? TimeoutMs { get; set; } = 30_000;
    public decimal? Seconds { get; set; } = 3;
    public decimal? ExitCode { get; set; } = 42;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(FailFast), nameof(CustomExit))]
    public partial int Behavior { get; set; }
    public bool FailFast => Behavior == 0;
    public bool CustomExit => Behavior == 2;

    public static int Number(decimal? value, int min, int max) =>
        value is { } n && n >= min && n <= max && n == decimal.Truncate(n)
            ? (int)n : throw new ArgumentException(Language.Read("bowl.normal.invalid"));
}

public sealed record BowlTools(string Tool, bool Available, bool RuntimeTool, bool Export)
{
    public bool Windows => OperatingSystem.IsWindows();
    public bool Linux => OperatingSystem.IsLinux();
    public bool Unsupported => !Windows && !Linux;
    public bool Missing => !Unsupported && !Available;
    public bool MissingExport => Windows && !Export;
    public string Platform => Windows ? "Windows" : "Linux";
    public IObservable<string?> Status => Language.Lookup(Available ? "bowl.normal.found" : "bowl.normal.missing");
    public IObservable<string?> RuntimeStatus => Language.Lookup(RuntimeTool ? "bowl.normal.found" : "bowl.normal.missing");
    public IObservable<string?> Guidance => Language.Lookup(Windows ? "bowl.normal.windows" : "bowl.normal.linux");

    public static BowlTools Probe()
    {
        var windows = OperatingSystem.IsWindows();
        var folder = Path.Combine(AppContext.BaseDirectory, "Applications", "Windows");
        var name = RuntimeInformation.OSArchitecture switch
        {
            Architecture.X86 => "procdump.exe",
            Architecture.X64 => "procdump64.exe",
            _ => "procdump64a.exe"
        };
        var runtime = windows ? "createdump.exe" : "createdump";
        var available = windows ? File.Exists(Path.Combine(folder, name)) :
            (Environment.GetEnvironmentVariable("PATH") ?? "")
                .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
                .Select(dir => Path.Combine(dir, "procdump"))
                .Any(path => OperatingSystem.IsLinux() && File.Exists(path) && (File.GetUnixFileMode(path) &
                    (UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute)) != 0);
        return new(windows ? name : "procdump", available,
            File.Exists(Path.Combine(RuntimeEnvironment.GetRuntimeDirectory(), runtime)) ||
            File.Exists(Path.Combine(AppContext.BaseDirectory, runtime)),
            File.Exists(Path.Combine(folder, "export.bat")));
    }
}
