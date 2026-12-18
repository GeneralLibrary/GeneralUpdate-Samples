using GeneralUpdate.Drivelution;

namespace Center.Samples.Drivelution;

/// <summary>Platform, privilege and the driver store, all read-only. See docs/doc/Drivelution-flow.md §2.</summary>
[SampleCode("Drivelution/InventorySample.cs")]
public sealed class InventorySample() : DrivelutionSample("inventory", 0)
{
    public override async Task ExecuteAsync(SampleContext context)
    {
        using var trace = Attach(context);
        context.Step("drivelution.shared.platform", 5);
        context.Log.Write(GeneralDrivelution.GetPlatformInfo().ToString());
        // pnputil /enum-drivers on Windows; lsmod followed by modinfo on Linux.
        context.Step("drivelution.inventory.scan", 30);
        var drivers = await GeneralDrivelution.GetInstalledDriversAsync(context.Token);
        context.Token.ThrowIfCancellationRequested();
        Output.Drivers = [.. drivers.OrderBy(d => d.Name, StringComparer.OrdinalIgnoreCase).Select(d => new DriverRow(d))];
        context.Log.Write($"{Output.Drivers.Length} installed driver(s) · {Output.Environment.System}");
        context.Step("drivelution.inventory.scan", 100);
    }
}
