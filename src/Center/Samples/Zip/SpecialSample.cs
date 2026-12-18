using System.Text;
using GeneralZip;
using ZipApi = GeneralZip.GeneralZip;

namespace Center.Samples.Zip;

/// <summary>Format-specific behavior, see GeneralZip/README.en.md.</summary>
[SampleCode("Zip/SpecialSample.cs")]
public sealed class SpecialSample() : ZipSample("special", 6)
{
    public override async Task ExecuteAsync(SampleContext context)
    {
        var assets = Prepare(context);
        var token = context.Token;
        void Card(string key, string detail)
        {
            Output.Cards = [.. Output.Cards, new(key, detail)];
            context.Steps.Report(new(key, Output.Cards.Length * 25, Detail: detail));
        }

        var rar = ZipApi.Registry.FindByName("RAR")?.Info;
        Card("zip.special.rar", rar == null ? "FindByName(\"RAR\") = null" : $"CanRead={rar.CanRead} · CanWrite={rar.CanWrite}");
        if (Formats.Single(f => f.Name == "BROTLI").Writable)
        {
            var path = Path.Combine(context.WorkPath, "readme.br");
            await ZipApi.CompressAsync(assets.TextFile, path, cancellationToken: token);
            using var stream = File.OpenRead(path);
            Card("zip.special.brotli", $"DetectFormat(Stream) = {ZipApi.DetectFormat(stream)?.Name ?? "null"} · .br → {ZipApi.DetectFormat(path)?.Name}");
        }
        else Card("zip.special.brotli", Language.Read("zip.flow.unavailable"));

        using var defaultReader = GeneralZipReader.Open(assets.Gbk);
        using var gbk = GeneralZipReader.Open(assets.Gbk, o => o.EntryNameEncoding = Encoding.GetEncoding("GBK"));
        var folder = Path.Combine(context.WorkPath, "gbk");
        ShowResult(context, "zip.special.gbk", gbk.ExtractToDirectory(folder, cancellationToken: token));
        context.VerifyFile(Path.Combine(folder, ZipFixtures.LegacyName), assets.TextFile);
        Card("zip.special.gbk", $"{defaultReader.Entries[0].FullName} → {gbk.Entries[0].FullName}");

        var volumes = Path.Combine(context.WorkPath, "x.zip");
        await ZipApi.CompressAsync(assets.Mixed, volumes, o => o.VolumeSize = 256 * 1024, token);
        using var multi = GeneralZipReader.Open(volumes + ".001");
        var output = Path.Combine(context.WorkPath, "volumes");
        ShowResult(context, "zip.special.split", multi.ExtractToDirectory(output, cancellationToken: token));
        context.VerifyFile(Path.Combine(output, Path.GetFileName(assets.Mixed)), assets.Mixed);
        Card("zip.special.split", string.Join(" · ", Directory.GetFiles(context.WorkPath, "x.zip.*").Order().Select(Path.GetFileName)));
    }
}
