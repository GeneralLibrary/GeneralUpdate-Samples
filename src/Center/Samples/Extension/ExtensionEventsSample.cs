using GeneralUpdate.Extension.Core;
using ServerSample;

namespace Center.Samples;

/// <summary>Follow download and install phases through host events. See docs/extension-system.md §2.</summary>
[SampleCode("Extension/ExtensionEventsSample.cs")]
public sealed class ExtensionEventsSample : ISample
{
    public string Id => "events";
    public Category Category => Category.Extension;
    public Version MinimumLibraryVersion => new(11, 0);
    public bool RequiresServer => true;
    public string DefaultParameter => "1.0.0";
    public string SwitchKey => "extension.events.uninstall";

    public async Task ExecuteAsync(SampleContext context)
    {
        var host = new ExtensionHostBuilder().ConfigureOptions(o =>
        {
            o.ServerUrl = $"{context.ServerAddress}/Extension";
            o.HostVersion = Version.Parse(context.Parameter).ToString();
            o.ExtensionsDirectory = Path.Combine(context.WorkPath, "extensions");
            o.UseSystemProxy = false;
        }).Build();
        using var lifetime = host as IDisposable;
        var ct = context.Token;
        host.ExtensionUpdateStatusChanged += (_, e) =>
        {
            context.Log.Write($"{e.ExtensionId} · {e.Phase} · {e.Status} · {e.Progress}% {e.ErrorMessage}");
            if (e.Phase == GeneralUpdate.Extension.Common.Enums.ExtensionUpdatePhase.Download)
                context.Step("core.shared.download", 10 + e.Progress * .5, context.Assets.PluginV2.Size * e.Progress / 100);
        };
        context.Step("extension.shared.query", 5);
        var response = await host.QueryExtensionsAsync(new(), ct);
        var plugin = response.Body?.Items.Single() ?? throw new InvalidDataException(response.Message);
        context.Log.Write($"{plugin.Id} · {plugin.Version} · {plugin.Hash}");
        context.Step("core.shared.download", 10);
        var zip = Path.Combine(context.WorkPath, "HelloPlugin_2.0.0.zip");
        if (!await host.DownloadExtensionAsync(DemoAssets.PluginId, zip, ct) ||
            SampleContext.Hash(zip) != context.Assets.PluginV2.Hash) throw new InvalidDataException(zip);
        context.Step("extension.shared.install", 70, plugin.FileSize);
        if (!await host.InstallExtensionAsync(zip, cancellationToken: ct)) throw new InvalidOperationException(nameof(host.InstallExtensionAsync));
        if (!context.Enabled) return;
        context.Step("extension.shared.uninstall", 90);
        if (!await host.UninstallExtensionAsync(DemoAssets.PluginId, ct)) throw new InvalidOperationException(nameof(host.UninstallExtensionAsync));
    }
}
