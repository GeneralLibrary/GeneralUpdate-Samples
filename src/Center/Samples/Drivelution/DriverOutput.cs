using System.Runtime.InteropServices;
using CommunityToolkit.Mvvm.ComponentModel;
using GeneralUpdate.Drivelution.Abstractions.Models;
using GeneralUpdate.Drivelution.Linux.Helpers;
using GeneralUpdate.Drivelution.Windows.Helpers;

namespace Center.Samples.Drivelution;

public sealed record DriverEnvironment(string Platform, string System, string Architecture, bool Supported, bool? Elevated)
{
    private static readonly Lazy<DriverEnvironment> Shared = new(Probe);
    public static DriverEnvironment Current => Shared.Value;
    public bool ElevatedNow => Elevated == true;
    public bool Unelevated => Elevated == false;
    public IObservable<string?> Rights => Language.Lookup(Elevated switch
    {
        true => "drivelution.shared.elevated", false => "drivelution.shared.unelevated", _ => "drivelution.shared.unsupported"
    });

    // The same privilege checks the pipeline's first step runs.
    private static DriverEnvironment Probe()
    {
        var system = RuntimeInformation.OSDescription;
        var architecture = RuntimeInformation.ProcessArchitecture.ToString();
        if (OperatingSystem.IsWindows()) return new("Windows", system, architecture, true, WindowsPermissionHelper.IsAdministrator());
        if (OperatingSystem.IsLinux()) return new("Linux", system, architecture, true, LinuxPermissionHelper.IsRoot());
        return new("Unsupported", system, architecture, false, null);
    }
}

public sealed record DriverRow(InstalledDriverInfo Driver)
{
    private bool Windows => DriverEnvironment.Current.Platform == "Windows";
    public string Identity => string.IsNullOrEmpty(Driver.PublishedName) || !Windows ? Driver.Name : $"{Driver.PublishedName} · {Driver.Name}.inf";
    public string Detail => string.Join(" · ", new[] { Driver.Provider, Driver.ClassName, Driver.Version, Driver.SignerName }
        .Where(value => !string.IsNullOrEmpty(value)));
    public bool Matches(string filter) =>
        Identity.Contains(filter, StringComparison.OrdinalIgnoreCase) || Detail.Contains(filter, StringComparison.OrdinalIgnoreCase);
}

public sealed record DriverVerdict(string Key, string Detail, bool Passed)
{
    public IObservable<string?> Title => Language.Lookup(Key);
}

public sealed record DriverResult(UpdateResult Result)
{
    public string Status => Result.Status.ToString();
    public bool Highlight => Result.RolledBack;
    public bool Failed => !Result.Success && !Result.RolledBack;
    public string Duration => $"{Result.DurationMs} ms";
    public string Summary => $"Success={Result.Success} · RolledBack={Result.RolledBack} · RestartRequired={Result.RestartRequired}";
    public string? Versions => Result.PreviousVersion is { } previous ? $"{previous} → {Result.InstalledVersion}" : Result.InstalledVersion;
    public string? Error => Result.Error is { } error ? $"{error.Code} · {error.Type} · {error.Message}" : null;
    public string[] StepLogs => [.. Result.StepLogs];
}

public sealed record DriverBackup(BackupManifest Manifest)
{
    public string Heading => $"{Manifest.DriverName} {Manifest.DriverVersion} · {Manifest.Source} · {Manifest.CreatedAtUtc:yyyy-MM-dd HH:mm:ss} UTC";
    public string Location => Manifest.BackupDirectory;
    public BackupFileEntry[] Files => [.. Manifest.Files];
}

public sealed record DriverBatchRow(DriverUpdateEntry Entry)
{
    public string Name => Entry.DriverInfo.Name;
    public string Order => Entry.DriverInfo.Metadata.TryGetValue("Priority", out var value) ? $"Metadata[\"Priority\"] = {value}" : "";
    public string Status => Entry.Result?.Status.ToString() ?? "";
    public bool Failed => !Entry.Success;
}

public sealed record DriverBatch(BatchUpdateResult Result)
{
    public string Summary => $"AllSucceeded={Result.AllSucceeded} · Succeeded={Result.SucceededCount} · Failed={Result.FailedCount} · {Result.Duration.TotalSeconds:F1} s";
    public DriverBatchRow[] Rows => [.. Result.Results.Select(entry => new DriverBatchRow(entry))];
}

public sealed partial class DriverOutput : ObservableObject
{
    public Language Text => Language.Instance;
    public DriverEnvironment Environment => DriverEnvironment.Current;
    [ObservableProperty] public partial bool Simulated { get; set; }
    [ObservableProperty] public partial string Notice { get; set; } = "";
    [ObservableProperty] public partial string Detail { get; set; } = "";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(VisibleDrivers))]
    public partial DriverRow[] Drivers { get; set; } = [];
    [ObservableProperty, NotifyPropertyChangedFor(nameof(VisibleDrivers))]
    public partial string Filter { get; set; } = "";
    public DriverRow[] VisibleDrivers => Filter.Trim() is { Length: > 0 } text ? [.. Drivers.Where(d => d.Matches(text))] : Drivers;
    [ObservableProperty] public partial DriverVerdict[] Verdicts { get; set; } = [];
    [ObservableProperty] public partial DriverCommand[] Commands { get; set; } = [];
    [ObservableProperty] public partial DriverResult? Result { get; set; }
    [ObservableProperty] public partial DriverBackup? Backup { get; set; }
    [ObservableProperty] public partial DriverBatch? Batch { get; set; }
    [ObservableProperty] public partial string Retention { get; set; } = "";

    public void Reset()
    {
        Simulated = false;
        Notice = Detail = Retention = "";
        Drivers = [];
        Verdicts = [];
        Commands = [];
        Result = null;
        Backup = null;
        Batch = null;
    }
}
