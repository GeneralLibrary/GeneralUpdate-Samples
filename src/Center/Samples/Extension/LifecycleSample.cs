using GeneralUpdate.Extension.Core;
using GeneralUpdate.Extension.Loader;
using Microsoft.Extensions.DependencyInjection;
using ServerSample;

namespace Center.Samples;

/// <summary>Install, activate, update, roll back and remove HelloPlugin. See docs/extension-system.md §§1–9.</summary>
[SampleCode("Extension/LifecycleSample.cs")]
public sealed class LifecycleSample : ISample
{
    public string Id => "lifecycle";
    public int Order => 0;
    public Category Category => Category.Extension;
    public Version MinimumLibraryVersion => new(11, 0);
    public bool RequiresServer => true;
    public string DefaultParameter => "1.0.0";
    public string SwitchKey => "extension.lifecycle.activate";

    public async Task ExecuteAsync(SampleContext context)
    {
        const string id = DemoAssets.PluginId;
        var ct = context.Token;
        var folder = Path.Combine(context.WorkPath, "extensions");
        using var loader = new AssemblyContextExtensionLoader();
        IExtensionHost host = new ExtensionHostBuilder()
            .ConfigureOptions(o =>
            {
                o.ServerUrl = $"{context.ServerAddress}/Extension";
                o.HostVersion = Version.Parse(context.Parameter).ToString();
                o.ExtensionsDirectory = folder;
                o.UseSystemProxy = false;
            })
            .ConfigureServices(services => services.AddSingleton<IExtensionLoader>(loader))
            .Build();
        using var lifetime = host as IDisposable;
        host.ExtensionUpdateStatusChanged += (_, e) =>
            context.Log.Write($"{e.Phase} · {e.Status} · {e.Progress}% {e.ErrorMessage}");
        context.Step("extension.shared.query", 5);
        var response = await host.QueryExtensionsAsync(new() { Id = id, Version = "1.0.0" }, ct);
        var first = response.Body?.Items.Single() ?? throw new InvalidDataException(response.Message);
        context.Log.Write($"{first.Id} · {first.Version} · {first.FileSize} B · {first.Hash}");
        context.Step("core.shared.download", 15);
        var zip = Path.Combine(context.WorkPath, $"{id}_1.0.0.zip");
        if (!await host.DownloadExtensionAsync($"{id}@1.0.0", zip, ct) ||
            SampleContext.Hash(zip) != first.Hash || first.Hash != context.Assets.PluginV1.Hash)
            throw new InvalidDataException(zip);
        context.Step("extension.shared.install", 30, first.FileSize);
        if (!await host.InstallExtensionAsync(zip, cancellationToken: ct)) throw new InvalidOperationException(nameof(host.InstallExtensionAsync));
        if (context.Enabled)
        {
            context.Step("extension.lifecycle.active", 40);
            await host.ActivateExtensionAsync(id, ct);
            var marker = Path.Combine(folder, id, "active.txt");
            var reference = loader.GetLoadContextReference(id);
            try { context.Log.Write(await File.ReadAllTextAsync(marker, ct)); }
            finally
            {
                await host.DeactivateExtensionAsync(id, CancellationToken.None);
                // Windows cannot replace a mapped DLL. Let the deactivation stack release its entry point first.
                await Task.Yield();
                for (var attempt = 0; reference?.IsAlive == true && attempt < 5; attempt++)
                {
                    GC.Collect();
                    GC.WaitForPendingFinalizers();
                }
            }
        }
        context.Step("extension.lifecycle.check", 55);
        var update = (await host.CheckForUpdatesAsync(ct)).Single(u => u.ExtensionId == id);
        context.Log.Write($"{update.InstalledVersion} → {update.AvailableVersion}");
        context.Step("extension.lifecycle.update", 65);
        if (update.Available?.Hash != context.Assets.PluginV2.Hash ||
            !await host.UpdateExtensionAsync(id, cancellationToken: ct) ||
            host.ExtensionCatalog.GetInstalledExtensionById(id)?.Version != update.AvailableVersion)
            throw new InvalidOperationException(nameof(host.UpdateExtensionAsync));
        context.Step("extension.lifecycle.rollback", 80);
        if (!await host.RollbackToAsync(id, first.Version, ct) ||
            host.ExtensionCatalog.GetInstalledExtensionById(id)?.Version != first.Version)
            throw new InvalidOperationException(nameof(host.RollbackToAsync));
        context.Step("extension.shared.uninstall", 95);
        if (!await host.UninstallExtensionAsync(id, ct) || host.ExtensionCatalog.GetInstalledExtensionById(id) != null)
            throw new InvalidOperationException(nameof(host.UninstallExtensionAsync));
    }
}
