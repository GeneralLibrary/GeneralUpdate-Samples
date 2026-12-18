using GeneralUpdate.Core;
using GeneralUpdate.Core.Configuration;

namespace Center.Samples;

/// <summary>Observe silent background polling and deferred installation. See docs/core-execution-flow.md §11.</summary>
[SampleCode("Core/SilentSample.cs")]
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
        var failure = new TaskCompletionSource<Exception>(TaskCreationOptions.RunContinuationsAsynchronously);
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
            .AddListenerException((_, e) => failure.TrySetResult(e.Exception));
        await bootstrap.LaunchAsync();
        using var poller = bootstrap.SilentOrchestrator!;
        using var cancellation = context.Token.Register(bootstrap.Cancel);
        try
        {
            await Task.WhenAny(failure.Task, poller.Completion).WaitAsync(context.Token);
        }
        finally
        {
            // Stop detaches ProcessExit, but the current cycle still owns the shared event bus.
            poller.Stop();
            await poller.Completion;
        }
        context.Token.ThrowIfCancellationRequested();
        if (failure.Task.IsCompletedSuccessfully) throw await failure.Task;
        context.Step("core.silent.staged", 100);
    }
}
