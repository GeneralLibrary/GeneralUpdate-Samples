using CommunityToolkit.Mvvm.ComponentModel;

namespace Center.Samples.Drivelution;

// What a scenario scripts: Seed puts that release in the store as the previously installed package,
// Problem is the code the connected device reports once the new package drives it, InstallExit is
// the exit code of every install command (3010 asks for a restart), Hang never answers an install,
// and Prompt asks the host through RestartPromptCallback instead of ignoring restarts.
public sealed record DriverScenario(string Id, int? Seed = null, int? Problem = null, int InstallExit = 0,
    bool Hang = false, bool Prompt = false)
{
    public const string Install = "install", DryRun = "dryrun", Restart = "restart", Upgrade = "upgrade",
        Current = "current", Device = "device", Denied = "denied", Timeout = "timeout";

    // Only pnputil can play these: the Windows driver store holds a previous release for the
    // version check and the export, and only pnputil answers with 3010.
    public bool WindowsOnly => Seed != null || InstallExit == 3010;
    public IObservable<string?> Title => Language.Lookup($"drivelution.pipeline.case.{Id}");
    public IObservable<string?> Info => Language.Lookup($"drivelution.pipeline.case.{Id}.info");
}

public sealed partial class DriverOptions : ObservableObject
{
    public Language Text => Language.Instance;
    public static DriverScenario[] Scenarios { get; } =
    [
        new(DriverScenario.Install), new(DriverScenario.DryRun), new(DriverScenario.Restart, InstallExit: 3010, Prompt: true),
        new(DriverScenario.Upgrade, Seed: 1), new(DriverScenario.Current, Seed: 2),
        new(DriverScenario.Device, Seed: 1, Problem: 10), new(DriverScenario.Denied, InstallExit: 5),
        new(DriverScenario.Timeout, Hang: true)
    ];
    public DriverScenario[] Choices { get; } = OperatingSystem.IsWindows() ? Scenarios : [.. Scenarios.Where(s => !s.WindowsOnly)];
    [ObservableProperty] public partial DriverScenario Scenario { get; set; } = Scenarios[0];
}
