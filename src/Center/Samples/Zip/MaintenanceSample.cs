using GeneralZip;
using ZipApi = GeneralZip.GeneralZip;

namespace Center.Samples.Zip;

/// <summary>GeneralZip/docs/ARCHITECTURE.md: archive maintenance rewrites the archive.</summary>
[SampleCode("Zip/MaintenanceSample.cs")]
public sealed class MaintenanceSample() : ZipSample("maintenance", 5)
{
    public override async Task ExecuteAsync(SampleContext context)
    {
        var assets = Prepare(context);
        var token = context.Token;
        var zip = Path.Combine(context.WorkPath, "edit.zip");
        var added = Path.Combine(assets.DirectoryPath, "data", "binary.bin");
        void Inspect(string key, string path, int percent)
        {
            using var reader = GeneralZipReader.Open(path);
            var names = string.Join(", ", reader.Entries.Select(e => e.FullName));
            var line = $"{reader.Format.Name} · {new FileInfo(path).Length:N0} B · {names}";
            Output.Detail += $"{Language.Read(key)}\n{line}\n";
            context.Steps.Report(new(key, percent, Detail: line));
        }
        await ZipApi.CompressAsync(assets.TextFile, zip, cancellationToken: token);
        Inspect("zip.flow.compress", zip, 20);
        ZipApi.Append(zip, added, cancellationToken: token);
        Inspect("zip.maintenance.append", zip, 45);
        ZipApi.Remove(zip, predicate: e => e.Name == "readme.txt", cancellationToken: token);
        Inspect("zip.maintenance.remove", zip, 70);
        if (!SevenZip)
        {
            context.Step("zip.maintenance.skipped", 100);
            return;
        }
        var seven = Path.Combine(context.WorkPath, "converted.7z");
        ZipApi.Convert(zip, seven, cancellationToken: token);
        Inspect("zip.maintenance.convert", seven, 90);
        ShowResult(context, "zip.flow.test", ZipApi.Test(seven, cancellationToken: token));
    }
}
