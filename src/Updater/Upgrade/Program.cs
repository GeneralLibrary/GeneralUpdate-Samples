using GeneralUpdate.Core;
using GeneralUpdate.Core.Configuration;
using GeneralUpdate.Core.Event;
using GeneralUpdate.Core.Ipc;

namespace UpdaterUpgrade;

/// <summary>
/// The Upgrade process of the updater that ships beside a Rust, Go or C++ program. It takes no
/// arguments: Core reads the contract the Client left in its encrypted IPC file and locates the
/// installation by walking up to generalupdate.manifest.json. It replaces the program's files,
/// writes the new version back and starts the program again.
/// See docs/core-execution-flow.md, section 10.
/// </summary>
internal static class Program
{
    private static async Task<int> Main()
    {
        // Started by hand, or a second time: nothing is pending.
        if (!File.Exists(EncryptedFileProcessContractProvider.GetDefaultFilePath()))
        {
            Say("nothing");
            return 0;
        }

        Exception? failure = null;
        var bootstrap = new GeneralUpdateBootstrap()
            .SetOption(Option.AppType, AppType.Upgrade)
            .Hooks<MainProgramHooks>()
            .AddListenerException((_, e) => failure = e.Exception);
        await bootstrap.LaunchAsync();

        // Core stops quietly when the hook before the update fails or declines: no exception
        // reaches the listener then, so the files having been replaced is what counts as success.
        failure ??= MainProgramHooks.Error is { } reason ? new InvalidOperationException(reason)
            : MainProgramHooks.Applied ? null : new InvalidOperationException("cancelled before the files were replaced");
        Say(failure == null ? "done" : $"failed {failure.Message}");
        return failure == null ? 0 : 1;
    }

    // "## upgrade ..." lines are this process's own; everything else on stdout is Core's trace.
    internal static void Say(string message) => Console.Out.WriteLine($"## upgrade {message}");
}
