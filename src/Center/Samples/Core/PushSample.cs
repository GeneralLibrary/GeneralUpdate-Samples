using System.Text.Json;
using GeneralUpdate.Core;
using GeneralUpdate.Core.Configuration;
using GeneralUpdate.Core.Download.Sources;
using GeneralUpdate.Core.Hubs;

namespace Center.Samples;

/// <summary>Consume one SignalR payload as a download source. See docs/core-execution-flow.md §1.</summary>
[SampleCode("Core/PushSample.cs")]
public sealed class PushSample : ISample
{
    public string Id => "push";
    public Category Category => Category.Core;
    public Version MinimumLibraryVersion => new(11, 0);
    public bool RequiresServer => true;

    public async Task ExecuteAsync(SampleContext context)
    {
        var install = DemoInstall.Prepare(context);
        var server = context.ServerAddress;
        context.Step("core.push.connect", 5);
        var received = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var hub = new UpgradeHubService($"{server}/UpgradeHub", appkey: "sample");
        hub.AddListenerReceive(message => received.TrySetResult(message));
        try
        {
            await hub.StartAsync().WaitAsync(context.Token);
            var message = await received.Task.WaitAsync(TimeSpan.FromSeconds(15), context.Token);
            context.Step("core.push.receive", 20);
            context.Log.Write(message);
            var packet = JsonSerializer.Deserialize<PushPayload>(message);
            if (packet?.AppType != (int)AppType.Upgrade || !new Uri(server).IsBaseOf(new Uri(packet.Url!)))
                throw new InvalidDataException(nameof(PushPayload));
            Exception? error = null;
            var bootstrap = new GeneralUpdateBootstrap()
                .SetSource($"{server}/Upgrade/Verification", "sample", $"{server}/Upgrade/Report", installPath: install)
                .DownloadSource(new PushDownloadSource(message))
                .AddListenerProgress((_, e) =>
                {
                    if (e.Progress is { } p) context.Step("core.shared.download", 20 + p.Percentage * .65, p.BytesDownloaded);
                })
                .AddListenerException((_, e) => error = e.Exception);
            using var cancellation = context.Token.Register(bootstrap.Cancel);
            await bootstrap.LaunchAsync();
            DemoInstall.Check(context, install, error);
        }
        finally { await hub.DisposeAsync(); }
    }
}
