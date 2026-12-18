using GeneralUpdate.Core;
using GeneralUpdate.Core.Configuration;
using GeneralUpdate.Core.Download.Models;

namespace Center.Samples;

/// <summary>Full in-place package, SHA256 and reports. See docs/core-execution-flow.md §§3–6.</summary>
[SampleCode("Core/StandardUpdateSample.cs")]
public sealed class StandardUpdateSample : ISample
{
    public string Id => "standard-update";
    public int Order => 0;
    public Category Category => Category.Core;
    public Version MinimumLibraryVersion => new(11, 0);
    public bool RequiresServer => true;
    public string SwitchKey => "core.shared.checksum";

    public async Task ExecuteAsync(SampleContext context)
    {
        var install = DemoInstall.Prepare(context);
        var server = context.ServerAddress;
        var recordId = 0;
        Exception? error = null;
        context.Step("core.shared.verify", 5);
        // Use the Upgrade-only scenario: the real OS pipeline runs without restarting the host.
        var bootstrap = new GeneralUpdateBootstrap()
            .SetSource($"{server}/Upgrade/Verification?inPlace", "sample", $"{server}/Upgrade/Report", installPath: install)
            .SetOption(Option.AppType, AppType.Client)
            .SetOption(Option.VerifyChecksum, context.Enabled)
            .AddListenerUpdateInfo((_, e) =>
            {
                foreach (var item in e.Info!.Body)
                {
                    recordId = item.RecordId;
                    context.Log.Write($"#{item.RecordId} {item.Version} · {item.Size} B · SHA256 {item.Hash}");
                    context.Step("core.shared.download", 10);
                }
            })
            .AddListenerProgress((_, e) =>
            {
                if (e.Progress is not { } p) return;
                context.Log.Write($"{p.AssetName} · {p.BytesDownloaded}/{p.TotalBytes} B · {p.Status}");
                context.Step("core.shared.download", 10 + p.Percentage * .55, p.BytesDownloaded);
                if (p.Status == DownloadStatus.Completed) context.Step("core.shared.apply", 70);
            })
            .AddListenerException((_, e) => error = e.Exception);
        using var cancellation = context.Token.Register(bootstrap.Cancel);
        await bootstrap.LaunchAsync();
        DemoInstall.Check(context, install, error);
        if (Version.Parse(context.Parameter) >= Version.Parse(context.Assets.V2.Version)) return;
        // Reporting is best-effort in Core. Confirm the server actually received this run's success receipt.
        context.Step("core.standard-update.report", 98);
        if (recordId == 0 || !context.Reports.TryGetValue(recordId, out var receipt) || receipt.Status != 2)
            throw new InvalidDataException($"/Upgrade/Report #{recordId}");
        context.Log.Write($"#{recordId} · status={receipt.Status} · type={receipt.Type}");
    }
}
