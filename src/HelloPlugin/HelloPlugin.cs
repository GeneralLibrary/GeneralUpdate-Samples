using GeneralUpdate.Extension.Core;

namespace HelloPlugin;

public sealed class HelloPlugin : IExtensionEntryPoint
{
    // The marker proves that the loader executed the installed assembly, not just a catalog update.
    private static string Marker => Path.Combine(Path.GetDirectoryName(typeof(HelloPlugin).Assembly.Location)!, "active.txt");

    public Task OnActivateAsync(IServiceProvider? services = null) =>
        File.WriteAllTextAsync(Marker, nameof(HelloPlugin));

    public Task OnDeactivateAsync()
    {
        File.Delete(Marker);
        return Task.CompletedTask;
    }
}
