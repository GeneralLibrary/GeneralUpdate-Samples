using GeneralUpdate.Core;
using GeneralUpdate.Core.Configuration;

namespace Center.Samples;

/// <summary>Observe silent background polling and deferred installation. See docs/core-execution-flow.md §11.</summary>
public sealed class SilentSample : ISample
{
    public string Id => "silent";
    public Category Category => Category.Core;
    public Version MinimumLibraryVersion => new(11, 0);
    public bool RequiresServer => true;
    public string ParameterKey => "core.silent.interval";
    public string DefaultParameter => "1";

    public async Task ExecuteAsync(SampleContext context)
    {
        var minutes = int.Parse(context.Parameter);
        ArgumentOutOfRangeException.ThrowIfLessThan(minutes, 1);
        var install = DemoInstall.Prepare(context with { Parameter = context.Assets.V1.Version });
        var server = context.ServerAddress;
        var failure = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        context.Step("core.silent.poll", 5);
        var bootstrap = new GeneralUpdateBootstrap()
            .SetSource($"{server}/Upgrade/Verification", "sample", $"{server}/Upgrade/Report", installPath: install)
            .SetOption(Option.Silent, true)
            .SetOption(Option.SilentPollIntervalMinutes, minutes)
            .SetOption(Option.LaunchClientAfterUpdate, false)
            .AddListenerUpdateInfo((_, e) => context.Log.Write($"Silent · {minutes} min · {e.Info?.Body?.Count}"))
            .AddListenerProgress((_, e) =>
            {
                if (e.Progress is { } p) context.Step("core.shared.download", 10 + p.Percentage * .8, p.BytesDownloaded);
            })
            .AddListenerException((_, e) => failure.TrySetException(e.Exception));
        using var cancellation = context.Token.Register(bootstrap.Cancel);
        await bootstrap.LaunchAsync();
        // Disposing detaches ProcessExit: never launch an updater when the user closes the demo.
        using var poller = bootstrap.SilentOrchestrator!;
        while (!poller.HasPreparedUpdate)
        {
            var completed = await Task.WhenAny(failure.Task, Task.Delay(100, context.Token));
            await completed;
        }
        context.Step("core.silent.staged", 100);
    }
}
