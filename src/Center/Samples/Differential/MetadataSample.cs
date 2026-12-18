using System.Text;
using GeneralUpdate.Differential;
using ServerSample;

namespace Center.Samples;

/// <summary>Read the BSDIFF header and integrity footer. See tests/DifferentialTest/Differ/PatchMetadataTests.cs.</summary>
[SampleCode("Differential/MetadataSample.cs")]
public sealed class MetadataSample : ISample
{
    public string Id => "metadata";
    public Category Category => Category.Differential;
    public Version MinimumLibraryVersion => new(10, 6);
    public bool RequiresServer => false;
    public string SwitchKey => "differential.metadata.verify";

    public async Task ExecuteAsync(SampleContext context)
    {
        var patch = context.Assets.Patch;
        context.Step("differential.metadata.header", 15);
        using var input = File.OpenRead(patch.Path);
        var magic = new byte[8];
        await input.ReadExactlyAsync(magic, context.Token);
        context.Log.Write($"{Encoding.ASCII.GetString(magic)} · {patch.Size} B · {patch.Hash}");
        context.Step("differential.metadata.footer", 55, patch.Size);
        // PatchFormatDetector is internal; Read invokes it and validates the layout before reading the footer.
        var metadata = PatchMetadata.Read(patch.Path);
        context.Log.Write($"CompressionFormat = {metadata.CompressionFormat}");
        context.Log.Write($"BaseSha256Hex = {metadata.BaseSha256Hex}");
        context.Log.Write($"TargetSha256Hex = {metadata.TargetSha256Hex}");
        if (!context.Enabled) return;
        context.Step("differential.shared.compare", 90);
        if (metadata.BaseSha256Hex != SampleContext.Hash(Path.Combine(DemoAssets.Source, "appdata.json")) ||
            metadata.TargetSha256Hex != SampleContext.Hash(Path.Combine(DemoAssets.Target, "appdata.json")))
            throw new InvalidDataException(patch.Path);
    }
}
