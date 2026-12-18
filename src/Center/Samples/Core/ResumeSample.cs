using GeneralUpdate.Core;
using GeneralUpdate.Core.Configuration;

namespace Center.Samples;

/// <summary>Retry a truncated HTTP response with or without Range. See docs/core-execution-flow.md §5.</summary>
[SampleCode("Core/ResumeSample.cs")]
public sealed class ResumeSample : ISample
{
    public string Id => "resume";
    public Category Category => Category.Core;
    public Version MinimumLibraryVersion => new(11, 0);
    public bool RequiresServer => true;
    public string SwitchKey => "core.resume.enabled";

    public async Task ExecuteAsync(SampleContext context)
    {
        var install = DemoInstall.Prepare(context);
        var server = context.ServerAddress;
        Exception? error = null;
        context.Step("core.shared.verify", 5);
        var bootstrap = new GeneralUpdateBootstrap()
            .SetSource($"{server}/Upgrade/Verification?inPlace&interrupt", "sample", $"{server}/Upgrade/Report", installPath: install)
            .SetOption(Option.EnableResume, context.Enabled)
            .SetOption(Option.RetryCount, 2)
            .AddListenerUpdateInfo((_, _) => context.Step("core.resume.interrupt", 15))
            .AddListenerMultiDownloadStatistics((_, e) =>
            {
                context.Step(context.Enabled ? "core.resume.range" : "core.shared.download",
                    15 + e.ProgressPercentage * .7, e.BytesReceived);
                context.Log.Write($"{e.BytesReceived}/{e.TotalBytesToReceive} B");
            })
            .AddListenerException((_, e) => error = e.Exception);
        using var cancellation = context.Token.Register(bootstrap.Cancel);
        await bootstrap.LaunchAsync();
        DemoInstall.Check(context, install, error);
    }
}
