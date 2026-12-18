using GeneralUpdate.Differential;
using ServerSample;

namespace Center.Samples;

/// <summary>Pack and extract a GUBUNDLE1 container. See tests/DifferentialTest/Bundle/BundleTests.cs.</summary>
[SampleCode("Differential/BundleSample.cs")]
public sealed class BundleSample : ISample
{
    public string Id => "bundle";
    public Category Category => Category.Differential;
    public Version MinimumLibraryVersion => new(10, 6);
    public bool RequiresServer => false;
    public string SwitchKey => "differential.bundle.raw";

    public async Task ExecuteAsync(SampleContext context)
    {
        var bundle = Path.Combine(context.WorkPath, "demo.gubundle");
        var extra = Path.Combine(DemoAssets.Target, "new_feature.dat");
        context.Step("differential.bundle.pack", 10);
        using (var writer = new BundleWriter())
        {
            using var patch = File.OpenRead(context.Assets.Patch.Path);
            await writer.AddAsync("appdata.json", patch, SampleContext.Hash(Path.Combine(DemoAssets.Target, "appdata.json")),
                cancellationToken: context.Token);
            if (context.Enabled)
            {
                using var raw = File.OpenRead(extra);
                await writer.AddAsync("new_feature.dat", raw, SampleContext.Hash(extra), true, context.Token);
            }
            using var output = File.Create(bundle);
            writer.WriteTo(output);
        }
        context.Step("differential.bundle.unpack", 55, new FileInfo(bundle).Length);
        using var reader = BundleReader.OpenFile(bundle);
        context.Log.Write($"GUBUNDLE1 · {reader.EntryCount}");
        foreach (var entry in reader.Entries)
        {
            context.Log.Write($"{entry.RelativePath} · {entry.Length} B · IsRaw={entry.IsRaw}");
            using var stream = reader.OpenEntryStream(entry);
            var output = Path.Combine(context.WorkPath, entry.IsRaw ? "raw" : "patch");
            await using (var file = File.Create(output)) await stream.CopyToAsync(file, context.Token);
            context.VerifyFile(output, entry.IsRaw ? extra : context.Assets.Patch.Path);
        }
    }
}
