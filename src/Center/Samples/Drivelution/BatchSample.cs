using System.Runtime.InteropServices;
using GeneralUpdate.Drivelution.Abstractions;
using GeneralUpdate.Drivelution.Abstractions.Configuration;
using GeneralUpdate.Drivelution.Abstractions.Models;
using GeneralUpdate.Drivelution.Core.Utilities;
using ServerSample;

namespace Center.Samples.Drivelution;

/// <summary>BatchUpdateAsync orders by priority; retention then keeps what a rollback may still need. See docs/doc/Drivelution-flow.md §9.</summary>
[SampleCode("Drivelution/BatchSample.cs")]
public sealed class BatchSample() : DrivelutionSample("batch", 4)
{
    public string SwitchKey => "drivelution.batch.parallel";

    public override async Task ExecuteAsync(SampleContext context)
    {
        using var trace = Attach(context);
        var work = Path.Combine(context.WorkPath, "batch");
        var system = new ScriptedSystem();
        // Listed against priority on purpose: the batch runs by priority, not by input order.
        (string Name, int Priority, string HardwareId)[] devices =
            [("camera", 0, @"USB\VID_1209&PID_7333"), ("sensor", 5, @"USB\VID_1209&PID_7332"), ("netcard", 10, @"USB\VID_1209&PID_7331")];
        var packages = devices.Select(device => (Device: device,
            Package: DemoAssets.WriteDriver(Path.Combine(work, device.Name), DemoAssets.DriverName + device.Name, "1.0.0", "03/02/2026", device.HardwareId)));
        DriverInfo[] drivers = [.. packages.Select(item =>
        {
            var info = new DriverInfo
            {
                Name = DemoAssets.DriverName + item.Device.Name, Version = item.Package.Version, FilePath = item.Package.Path,
                TargetOS = system.Platform, Architecture = RuntimeInformation.ProcessArchitecture.ToString()
            };
            info.Metadata["Priority"] = item.Device.Priority.ToString();
            return info;
        })];
        var broken = drivers[0].FilePath;
        if (OperatingSystem.IsWindows())
            foreach (var device in devices) system.Connect(device.HardwareId, device.Name == "camera" ? 10 : null);
        else
            // Linux has no device verification here; its package manager refuses the package instead.
            system.InstallExitCode = file => file == Path.GetFileName(broken) ? 1 : 0;
        var strategy = new UpdateStrategy { BackupPath = Path.Combine(work, "backups"), FailOnVerificationFailure = true };
        if (context.Enabled) strategy.MaxDegreeOfParallelism = 2;
        var options = new DrivelutionOptions
        {
            DefaultBackupPath = strategy.BackupPath,
            DefaultTimeoutSeconds = 30,
            DefaultRetryIntervalSeconds = 1,
            // A rehearsal: report the missing privilege, then continue to the scripted install.
            ForceTerminateOnPermissionFailure = false,
            // Leave every backup for the retention step below.
            AutoCleanupBackups = false
        };
        var updater = system.CreateUpdater(options);
        system.Executed += command =>
        {
            context.Log.Write($"{command.Text} → exit {command.ExitCode}");
            Output.Commands = [.. Output.Commands, command];
        };
        Output.Simulated = true;
        var progress = new InlineProgress<UpdateProgress>(p => context.Steps.Report(new("drivelution.batch.update", 5 + p.Percentage * .85,
            Detail: p.Message, Highlight: p.Message.StartsWith("FAIL"))));
        var batch = await updater.BatchUpdateAsync(drivers, strategy,
            context.Enabled ? BatchMode.Parallel : BatchMode.Sequential, progress, context.Token);
        Output.Batch = new(batch);
        foreach (var entry in batch.Results)
            foreach (var line in entry.Result?.StepLogs ?? []) context.Log.Write($"{entry.DriverInfo.Name} · {line}");

        context.Step("drivelution.batch.retention", 92);
        var before = await updater.ListBackupsAsync(strategy.BackupPath, context.Token);
        // A backup that a running update may still roll back to is pinned, and retention leaves it alone.
        var pinned = before.First(backup => backup != before[0]);
        using var pin = BackupManifestStore.Pin(pinned.BackupDirectory);
        var purged = await updater.PurgeBackupsAsync(strategy.BackupPath, 1, context.Token);
        var after = await updater.ListBackupsAsync(strategy.BackupPath, context.Token);
        Output.Retention = $"{before.Count} backups · PurgeBackupsAsync(keep = 1) deleted {purged} · {after.Count} left · pinned {Path.GetFileName(pinned.BackupDirectory)}";
        context.Log.Write(Output.Retention);
    }
}
