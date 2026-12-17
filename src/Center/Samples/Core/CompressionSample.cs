using System.Text;
using GeneralUpdate.Core.Compress;
using GeneralUpdate.Core.Configuration;
using ServerSample;

namespace Center.Samples;

/// <summary>Round-trip an application archive without a server. See docs/core-execution-flow.md §6.</summary>
public sealed class CompressionSample : ISample
{
    public string Id => "compression";
    public Category Category => Category.Core;
    public Version MinimumLibraryVersion => new(11, 0);
    public bool RequiresServer => false;
    public string SwitchKey => "core.compression.latest";

    public Task ExecuteAsync(SampleContext context)
    {
        var source = context.Enabled ? DemoAssets.Target : DemoAssets.Source;
        var archive = Path.Combine(context.WorkPath, "app.zip");
        var output = Directory.CreateDirectory(Path.Combine(context.WorkPath, "extracted")).FullName;
        context.Step("core.compression.pack", 5);
        CompressProvider.Compress(Format.Zip, source, archive, false, Encoding.UTF8);
        var size = new FileInfo(archive).Length;
        context.Log.Write($"{source} → {archive} · {size} B");
        context.Step("core.compression.unpack", 50, size);
        CompressProvider.Decompress(Format.Zip, archive, output, Encoding.UTF8);
        context.Step("differential.shared.compare", 90, size);
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
            context.VerifyFile(Path.Combine(output, Path.GetRelativePath(source, file)), file);
        return Task.CompletedTask;
    }
}
