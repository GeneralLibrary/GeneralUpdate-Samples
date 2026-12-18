using System.Diagnostics;
using GeneralZip;
using GeneralZip.Abstractions;
using ZipApi = GeneralZip.GeneralZip;

namespace Center.Samples.Zip;

/// <summary>GeneralZip/samples/GeneralZip.Samples: use the path facade for all three stages.</summary>
[SampleCode("Zip/FlowSample.cs")]
public sealed class FlowSample() : ZipSample("flow", 1)
{
    public override async Task ExecuteAsync(SampleContext context)
    {
        var assets = Prepare(context);
        if (!Format.Writable) throw new NotSupportedException(Language.Read(Format.ReadOnly ? "zip.flow.readonly" : "zip.flow.unavailable"));
        var source = string.IsNullOrWhiteSpace(Source) ? Format.SingleFile ? assets.Mixed : assets.DirectoryPath :
            Path.GetFullPath(Source.Trim());
        var relative = Path.GetRelativePath(source, context.WorkPath);
        if (Directory.Exists(source) && (Format.SingleFile || !Path.IsPathRooted(relative) &&
                relative.Split(Path.DirectorySeparatorChar)[0] != ".."))
            throw new ArgumentException(Language.Read("zip.flow.badsource"));
        var token = context.Token;
        var archive = Path.Combine(context.WorkPath, "sample" + Format.Extension);
        var destination = Path.Combine(context.WorkPath, "extracted");
        // The facade relays OverallProgress through options.Progress, but writers do not know the input total.
        var length = File.Exists(source) ? new FileInfo(source).Length :
            new DirectoryInfo(source).EnumerateFiles("*", new EnumerationOptions { RecurseSubdirectories = true,
                AttributesToSkip = FileAttributes.ReparsePoint, IgnoreInaccessible = false }).Sum(file =>
            {
                token.ThrowIfCancellationRequested();
                return file.Length;
            });
        IProgress<ArchiveProgress> Progress(string key, double start, double span) =>
            new InlineProgress<ArchiveProgress>(p => Report(context, key, start, span, p, length));

        context.Step("zip.flow.compress", 0);
        await ZipApi.CompressAsync(source, archive, o =>
        {
            o.Level = Level;
            o.Progress = Progress("zip.flow.compress", 0, 40);
        }, token);
        Output.Detail = $"{Path.GetFileName(archive)} · {new FileInfo(archive).Length:N0} B · {ZipApi.DetectFormat(archive)?.Name}";
        context.Step("zip.flow.test", 40);
        var test = ZipApi.Test(archive, o => o.Progress = Progress("zip.flow.test", 40, 25), token);
        ShowResult(context, "zip.flow.test", test);
        context.Step("zip.flow.extract", 65);
        var result = await ZipApi.ExtractAsync(archive, destination,
            o => o.Progress = Progress("zip.flow.extract", 65, 35), new ExtractionOptions { ErrorPolicy = ErrorPolicy.SkipAll }, token);
        ShowResult(context, "zip.flow.extract", result);
        Output.Detail += $"\n{destination}";
    }
}

/// <summary>Measure the same mixed file with each writable format; see GeneralZip/docs/BENCHMARKS.md.</summary>
[SampleCode("Zip/FlowSample.cs")]
public sealed class MatrixSample() : ZipSample("matrix", 2)
{
    public override async Task ExecuteAsync(SampleContext context)
    {
        var file = Prepare(context).Mixed;
        var bytes = new FileInfo(file).Length;
        var formats = Formats.Where(f => f.Writable).ToArray();
        for (var i = 0; i < formats.Length; i++)
        {
            context.Token.ThrowIfCancellationRequested();
            var format = formats[i];
            var archive = Path.Combine(context.WorkPath, "mixed" + format.Extension);
            context.Steps.Report(new("zip.matrix.measure", 100d * i / formats.Length, Detail: format.Name));
            var timer = Stopwatch.StartNew();
            await ZipApi.CompressAsync(file, archive, o => o.Level = CompressionLevelChoice.Optimal, context.Token);
            timer.Stop();
            var row = new Measurement(format.Name, new FileInfo(archive).Length, timer.Elapsed.TotalMilliseconds, bytes);
            Output.Measurements = [.. Output.Measurements, row];
            context.Log.Write($"{row.Format}: {row.Bytes:N0} B · {row.Milliseconds:N2} ms · {row.Ratio:P1}");
        }
    }
}
