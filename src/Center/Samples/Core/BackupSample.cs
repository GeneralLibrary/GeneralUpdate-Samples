using GeneralUpdate.Core;
using GeneralUpdate.Core.Configuration;
using GeneralUpdate.Core.FileSystem;
using ServerSample;

namespace Center.Samples;

/// <summary>Restore a real pre-update snapshot after applying v2. See docs/core-execution-flow.md §§3, 13.</summary>
[SampleCode("Core/BackupSample.cs")]
public sealed class BackupSample : ISample
{
    public string Id => "backup";
    public Category Category => Category.Core;
    public Version MinimumLibraryVersion => new(11, 0);
    public bool RequiresServer => true;
    public string SwitchKey => "core.backup.enabled";

    public async Task ExecuteAsync(SampleContext context)
    {
        var install = DemoInstall.Prepare(context);
        var server = context.ServerAddress;
        Exception? error = null;
        context.Step("core.shared.verify", 5);
        var bootstrap = new GeneralUpdateBootstrap()
            .SetSource($"{server}/Upgrade/Verification?inPlace", "sample", $"{server}/Upgrade/Report", installPath: install)
            .SetOption(Option.BackupEnabled, context.Enabled)
            .AddListenerMultiDownloadStatistics((_, e) =>
                context.Step("core.shared.download", 10 + e.ProgressPercentage * .6, e.BytesReceived))
            .AddListenerException((_, e) => error = e.Exception);
        using var cancellation = context.Token.Register(bootstrap.Cancel);
        await bootstrap.LaunchAsync();
        DemoInstall.Check(context, install, error);
        if (!context.Enabled || Version.Parse(context.Parameter) >= Version.Parse(context.Assets.V2.Version)) return;
        context.Step("core.backup.restore", 97);
        var backup = StorageManager.GetLatestBackup(install) ?? throw new DirectoryNotFoundException(install);
        context.Log.Write(backup);
        await StorageManager.RestoreAsync(backup, install);
        context.VerifyFile(Path.Combine(install, "appdata.json"), Path.Combine(DemoAssets.Source, "appdata.json"));
    }
}
