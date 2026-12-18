using GeneralUpdate.Differential.Abstractions;
using GeneralUpdate.Differential.Differ;
using ServerSample;

namespace Center.Samples;

/// <summary>Round-trip one file and compare SHA256. See tests/DifferentialTest/Differ/BsdiffDifferTests.cs.</summary>
[SampleCode("Differential/BinarySample.cs")]
public sealed class BinarySample : ISample
{
    public string Id => "binary";
    public Category Category => Category.Differential;
    public Version MinimumLibraryVersion => new(10, 6);
    public bool RequiresServer => false;
    public string SwitchKey => "differential.binary.json";

    public async Task ExecuteAsync(SampleContext context)
    {
        var file = context.Enabled ? "appdata.json" : Path.Combine("config", "settings.ini");
        var source = Path.Combine(DemoAssets.Source, file);
        var target = Path.Combine(DemoAssets.Target, file);
        var patch = Path.Combine(context.WorkPath, "file.patch");
        var output = Path.Combine(context.WorkPath, "restored");
        IBinaryDiffer differ = new BsdiffDiffer();
        context.Step("differential.shared.clean", 10);
        await differ.CleanAsync(source, target, patch, context.Token);
        context.Log.Write($"{file} → {patch} · {new FileInfo(patch).Length} B");
        context.Step("differential.shared.dirty", 55, new FileInfo(source).Length);
        await differ.DirtyAsync(source, output, patch, context.Token);
        context.Step("differential.shared.compare", 95, new FileInfo(output).Length);
        context.VerifyFile(output, target);
    }
}
