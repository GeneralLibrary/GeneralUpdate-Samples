using GeneralZip;
using GeneralZip.Abstractions;
using ZipApi = GeneralZip.GeneralZip;

namespace Center.Samples.Zip;

/// <summary>GeneralZip/docs/ARCHITECTURE.md: path-backed entry streams and guarded extraction.</summary>
[SampleCode("Zip/BrowserSample.cs")]
public sealed class BrowserSample() : ZipSample("browser", 4)
{
    public override async Task ExecuteAsync(SampleContext context)
    {
        var assets = Prepare(context);
        var token = context.Token;
        var archive = Path.Combine(context.WorkPath, "browse.zip");
        context.Step("zip.flow.compress", 0);
        await ZipApi.CompressAsync(assets.DirectoryPath, archive, cancellationToken: token);
        context.Step("zip.browser.list", 30);
        using (var reader = GeneralZipReader.Open(archive))
        {
            Output.Entries = reader.Entries.Select(e => new ZipEntry(archive, e)).ToArray();
            reader.EntryStarted += (_, e) => context.Log.Write($"EntryStarted · {e.EntryName}");
            reader.EntryProgress += (_, e) => Output.EntryPercent = e.Percent;
            reader.EntryCompleted += (_, e) => context.Log.Write($"EntryCompleted · {e.EntryName}");
            reader.OverallProgress += (_, p) => Report(context, "zip.browser.test", 30, 55, p);
            ShowResult(context, "zip.browser.test", reader.TestAll(new() { ErrorPolicy = ErrorPolicy.SkipAll }, token));
        }
        context.Step("zip.browser.guard", 85);
        using var probe = GeneralZipReader.Open(assets.UnsafeArchive);
        probe.EntryFailed += (_, e) => context.Log.Write($"EntryFailed · {e.EntryName}");
        var target = Path.Combine(context.WorkPath, "guard");
        var refusal = probe.ExtractToDirectory(target, new() { ErrorPolicy = ErrorPolicy.SkipAll }, token);
        if (refusal.FailedCount != 1 || refusal.ProcessedCount != 0 || refusal.Failures[0].EntryName != "../evil.txt" ||
            refusal.Failures[0].Exception is not ArchiveException error ||
            !error.Message.Contains("Unsafe entry path", StringComparison.OrdinalIgnoreCase) ||
            File.Exists(Path.Combine(context.WorkPath, "evil.txt")))
            throw new InvalidDataException(Language.Read("zip.browser.unexpected"));
        Output.Rejected = true;
        Output.Results = [.. Output.Results, new("zip.browser.guard", refusal)];
        context.Step("zip.browser.rejected", 100);
    }
}
