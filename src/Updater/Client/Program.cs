using GeneralUpdate.Core;
using GeneralUpdate.Core.Configuration;
using GeneralUpdate.Core.Event;

namespace UpdaterClient;

/// <summary>
/// The Client process of the updater that ships beside a Rust, Go or C++ program. It does what a
/// .NET host does in-process: verify against the server, download the packages, hand them to
/// Upgrade.exe through Core's encrypted IPC file and start that process.
/// See docs/core-execution-flow.md, sections 3 and 9.
/// </summary>
internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        Options options;
        try { options = Options.Parse(args); }
        catch (ArgumentException error)
        {
            await Console.Error.WriteLineAsync(error.Message);
            await Console.Error.WriteLineAsync(Options.Usage);
            return 2;
        }

        Exception? failure = null;
        var staged = false;
        var percent = -1;
        var bootstrap = new GeneralUpdateBootstrap()
            .SetSource(options.UpdateUrl, options.AppKey, options.ReportUrl, installPath: options.InstallPath)
            .SetOption(Option.AppType, AppType.Client)
            .AddListenerUpdateInfo((_, e) =>
            {
                foreach (var item in e.Info?.Body ?? [])
                {
                    staged = true;
                    Say($"info #{item.RecordId} {item.Version} {item.Size} B {item.Hash}");
                }
            })
            .AddListenerProgress((_, e) =>
            {
                // Core reports every chunk; one line per percent keeps the output readable.
                if (e.Progress is not { } progress || (int)progress.Percentage == percent) return;
                percent = (int)progress.Percentage;
                Say($"progress {percent} {progress.BytesDownloaded}/{progress.TotalBytes} B {progress.Status}");
            })
            .AddListenerException((_, e) => failure = e.Exception);
        await bootstrap.LaunchAsync();

        Say(failure == null ? staged ? "staged" : "latest" : $"failed {failure.Message}");
        return failure == null ? 0 : 1;
    }

    // "## client ..." lines are this process's own; everything else on stdout is Core's trace.
    internal static void Say(string message) => Console.Out.WriteLine($"## client {message}");
}
