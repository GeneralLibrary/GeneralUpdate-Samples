using GeneralUpdate.Core;
using GeneralUpdate.Core.Configuration;

namespace Center.Samples;

/// <summary>Inspect Core callbacks during a full transfer. See docs/core-execution-flow.md §§3–5.</summary>
[SampleCode("Core/EventsSample.cs")]
public sealed class EventsSample : ISample
{
    public string Id => "events";
    public Category Category => Category.Core;
    public Version MinimumLibraryVersion => new(11, 0);
    public bool RequiresServer => true;
    public string SwitchKey => "core.events.statistics";

    public async Task ExecuteAsync(SampleContext context)
    {
        var install = DemoInstall.Prepare(context);
        var server = context.ServerAddress;
        Exception? error = null;
        context.Step("core.shared.verify", 5);
        var bootstrap = new GeneralUpdateBootstrap()
            .SetSource($"{server}/Upgrade/Verification?inPlace", "sample", $"{server}/Upgrade/Report", installPath: install)
            .AddListenerUpdateInfo((_, e) => context.Log.Write($"UpdateInfo · {e.Info?.Body?.Count}"))
            .AddListenerProgress((_, e) =>
            {
                if (e.Progress is not { } p) return;
                context.Log.Write($"Progress · {p.Status} · {p.AssetName} · {p.Percentage:F1}%");
                context.Step("core.shared.download", 10 + p.Percentage * .8, p.BytesDownloaded);
            })
            .AddListenerMultiDownloadStatistics((_, e) =>
            {
                if (context.Enabled)
                    context.Log.Write($"MultiDownloadStatistics · {e.BytesReceived}/{e.TotalBytesToReceive} B · {e.Speed}");
            })
            .AddListenerException((_, e) =>
            {
                context.Log.Write($"Exception · {e.Message}");
                error = e.Exception;
            });
        using var cancellation = context.Token.Register(bootstrap.Cancel);
        await bootstrap.LaunchAsync();
        DemoInstall.Check(context, install, error);
    }
}
