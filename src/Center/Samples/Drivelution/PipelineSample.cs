using System.Runtime.InteropServices;
using GeneralUpdate.Drivelution.Abstractions;
using GeneralUpdate.Drivelution.Abstractions.Configuration;
using GeneralUpdate.Drivelution.Abstractions.Models;
using GeneralUpdate.Drivelution.Core.Utilities;
using ServerSample;

namespace Center.Samples.Drivelution;

/// <summary>The platform updater's real pipeline over a scripted ICommandRunner. See docs/doc/Drivelution-flow.md §§4, 7–8.</summary>
[SampleCode("Drivelution/PipelineSample.cs")]
public sealed class PipelineSample() : DrivelutionSample("pipeline", 3), ISample
{
    public DriverOptions Options { get; } = new();
    object ISample.Options => Options;

    public override async Task ExecuteAsync(SampleContext context)
    {
        using var trace = Attach(context);
        var scenario = Options.Scenario;
        var release = scenario.Seed == 2 ? context.Assets.DriverV1 : context.Assets.DriverV2;
        var backups = Path.Combine(context.WorkPath, "backups");
        var system = new ScriptedSystem
        {
            HangOnInstall = scenario.Hang,
            InstallExitCode = scenario.InstallExit == 0 ? null : _ => scenario.InstallExit
        };
        if (scenario.Seed is { } seed)
        {
            system.Seed((seed == 1 ? context.Assets.DriverV1 : context.Assets.DriverV2).Path);
            system.Connect(DemoAssets.DriverHardwareId, scenario.Problem);
        }
        var strategy = new UpdateStrategy
        {
            // Incremental compares the package with what the store already holds.
            Mode = scenario.Seed == null ? UpdateMode.Full : UpdateMode.Incremental,
            // A dry run keeps every step that touches the system out of the pipeline.
            DryRun = scenario.Id == DriverScenario.DryRun,
            BackupPath = backups,
            FailOnVerificationFailure = true,
            RestartMode = scenario.Prompt ? RestartMode.Prompt : RestartMode.None,
            RetryCount = 2,
            RetryIntervalSeconds = 1,
            TimeoutSeconds = scenario.Hang ? 1 : 0
        };
        var options = new DrivelutionOptions
        {
            DefaultBackupPath = backups,
            DefaultTimeoutSeconds = 30,
            DefaultRetryCount = 2,
            DefaultRetryIntervalSeconds = 1,
            // A rehearsal: report the missing privilege, then continue to the scripted install.
            ForceTerminateOnPermissionFailure = false,
            // The library never restarts on its own. It asks the host, and the host postpones here.
            RestartPromptCallback = message =>
            {
                context.Log.Write($"RestartPromptCallback · {message}");
                return Task.FromResult(false);
            }
        };
        var updater = system.CreateUpdater(options);
        system.Executed += command =>
        {
            context.Log.Write($"{command.Text} → exit {command.ExitCode}");
            Output.Commands = [.. Output.Commands, command];
        };
        Output.Simulated = true;
        // Each report names the step that is starting. The last one repeats 100% for "Completed" or "Failed".
        var progress = new InlineProgress<UpdateProgress>(p =>
        {
            if (p.StepName is not ("Completed" or "Failed"))
                context.Steps.Report(new("drivelution.pipeline.step", 5 + p.Percentage * .9, Detail: p.StepName));
        });
        var driver = new DriverInfo
        {
            // The package's own name: a Linux .deb carries its version and architecture in the file name.
            Name = DemoAssets.DriverName, Version = release.Version, FilePath = release.Path,
            TargetOS = system.Platform, Architecture = RuntimeInformation.ProcessArchitecture.ToString(),
            Hash = release.Hash, HashAlgorithm = "SHA256"
        };
        var result = await updater.UpdateAsync(driver, strategy, progress, context.Token);
        Output.Result = new(result);
        if (result.BackupPath is { } backup && BackupManifestStore.Load(backup) is { } manifest) Output.Backup = new(manifest);
        foreach (var line in result.StepLogs) context.Log.Write(line);
        if (scenario.Id == DriverScenario.Upgrade && result.BackupPath is { } previous)
        {
            context.Step("drivelution.pipeline.rollback", 98);
            // Rollback removes the package that was just installed and reinstalls the exported one.
            if (!await updater.RollbackAsync(previous, context.Token))
                throw new InvalidOperationException(nameof(updater.RollbackAsync));
        }
        context.Steps.Report(new("drivelution.pipeline.result", 100,
            Detail: result.Error is { } error ? $"{result.Status} · {error.Code}" : result.Status.ToString(), Highlight: result.RolledBack));
        context.Token.ThrowIfCancellationRequested();
    }
}
