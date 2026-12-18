using System.Runtime.InteropServices;
using GeneralUpdate.Drivelution;
using GeneralUpdate.Drivelution.Abstractions.Configuration;
using GeneralUpdate.Drivelution.Abstractions.Models;
using ServerSample;

namespace Center.Samples.Drivelution;

/// <summary>Parse a package, then let the three validators and a dry run judge it. See docs/doc/Drivelution-flow.md §5.</summary>
[SampleCode("Drivelution/ValidateSample.cs")]
public sealed class ValidateSample() : DrivelutionSample("validate", 1)
{
    public string SwitchKey => "drivelution.validate.tamper";

    public override async Task ExecuteAsync(SampleContext context)
    {
        using var trace = Attach(context);
        var release = context.Assets.DriverV2;
        // Work on a copy: the damaged case changes the package.
        var folder = Path.Combine(context.WorkPath, "package");
        DemoAssets.CopyDirectory(context.Assets.DriverV2Directory, folder);
        // The dry run still passes the privilege step while the app is not elevated.
        var updater = GeneralDrivelution.Create(new DrivelutionOptions { ForceTerminateOnPermissionFailure = false });
        context.Step("drivelution.validate.scan", 5);
        var driver = (await updater.GetDriversFromDirectoryAsync(folder, null, context.Token)).Single();
        // Only the INF states a release date.
        context.Log.Write(string.Join(" · ", new[] { driver.Name, driver.Version, driver.ReleaseDate == default ? "" : driver.ReleaseDate.ToString("yyyy-MM-dd"),
            driver.Description, driver.HardwareId }.Where(value => value.Length > 0)));
        context.Log.Write($"{driver.TargetOS} {driver.Architecture} · ComputedSHA256 {driver.Metadata["ComputedSHA256"]}");
        Output.Detail = $"{Path.GetFileName(driver.FilePath)} · SHA256 {release.Hash}";
        if (context.Enabled)
        {
            // The release record still carries the hash of the intact file.
            await using var damaged = new FileStream(driver.FilePath, FileMode.Append, FileAccess.Write, FileShare.Read);
            await damaged.WriteAsync("; damaged by the sample\r\n"u8.ToArray(), context.Token);
        }

        // The hash an integrity check expects comes from the release record, never from the file itself.
        DriverInfo Package(Action<DriverInfo>? set = null)
        {
            var package = new DriverInfo
            {
                Name = driver.Name, Version = driver.Version, FilePath = driver.FilePath,
                TargetOS = driver.TargetOS, Architecture = driver.Architecture
            };
            set?.Invoke(package);
            return package;
        }
        async Task Judge(string key, string step, int percent, DriverInfo package, string detail)
        {
            var passed = await updater.ValidateAsync(package, context.Token);
            Output.Verdicts = [.. Output.Verdicts, new(key, detail, passed)];
            context.Log.Write($"{key} · {(passed ? "PASS" : "REJECTED")} · {detail}");
            context.Step(step, percent);
        }
        var otherOs = OperatingSystem.IsWindows() ? "Linux" : "Windows";
        var currentArchitecture = RuntimeInformation.ProcessArchitecture.ToString();
        var otherArchitecture = new[] { "X64", "Arm64", "X86" }.First(a => !a.Equals(currentArchitecture, StringComparison.OrdinalIgnoreCase));
        await Judge("drivelution.validate.integrity", "drivelution.validate.hash", 30, Package(p => p.Hash = release.Hash), "HashAlgorithm = SHA256");
        await Judge("drivelution.validate.signature", "drivelution.validate.signer", 45,
            Package(p => p.TrustedPublishers = ["GeneralUpdate Samples"]), "TrustedPublishers = [GeneralUpdate Samples]");
        await Judge("drivelution.validate.os", "drivelution.validate.compatibility", 60, Package(p => p.TargetOS = otherOs), $"TargetOS = {otherOs}");
        await Judge("drivelution.validate.architecture", "drivelution.validate.compatibility", 70,
            Package(p => p.Architecture = otherArchitecture), $"Architecture = {otherArchitecture}");

        // DryRun keeps Backup, Install and Verify out of the pipeline: only the gates run.
        context.Step("drivelution.validate.gate", 85);
        var gate = await updater.UpdateAsync(Package(p => p.Hash = release.Hash), new UpdateStrategy { DryRun = true },
            cancellationToken: context.Token);
        Output.Verdicts = [.. Output.Verdicts, new("drivelution.validate.dryrun", $"DryRun = true · {gate.Status}", gate.Success)];
        foreach (var line in gate.StepLogs) context.Log.Write(line);
    }
}
