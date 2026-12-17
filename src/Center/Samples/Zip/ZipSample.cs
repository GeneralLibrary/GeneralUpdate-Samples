using CommunityToolkit.Mvvm.ComponentModel;
using GeneralZip;
using GeneralZip.Abstractions;
using GeneralZip.Native;
using ZipApi = GeneralZip.GeneralZip;

namespace Center.Samples.Zip;

public sealed record ZipFormat(string Name, string Extension, bool SingleFile = false, bool Codec = false)
{
    private readonly ArchiveFormatInfo? _info = ZipApi.Registry.FindByName(Name)?.Info;
    // GeneralZip exposes the native codec group under one shared capability bit.
    public bool Available => _info?.CanRead == true && (!Codec ||
        (NativeCoreLoader.Capabilities & NativeCoreLoader.CapabilityXz) != 0);
    public bool Writable => Available && _info!.CanWrite;
    public bool ReadOnly => Available && !Writable;
    public IObservable<string?> Status => Language.Lookup(!Available ? "zip.flow.unavailable" :
        ReadOnly ? "zip.flow.readonly" : "zip.flow.writable");
}

public abstract partial class ZipSample(string id, int order) : ObservableObject, ISample
{
    public string Id => id;
    public int Order => order;
    public Category Category => Category.Zip;
    public bool RequiresServer => false;
    public Version MinimumLibraryVersion => new(1, 0);
    public Language Text => Language.Instance;
    object ISample.Options => this;
    object ISample.Output => Output;
    public ZipOutput Output { get; } = new();
    public bool Flow => Id == "flow";
    public bool Encryption => Id == "encryption";
    public bool Native { get; } = NativeCoreLoader.TryLoad();
    public string? NativeVersion => GeneralZipNative.CoreVersion;
    public static ZipFormat[] Formats { get; } =
    [
        new("ZIP", ".zip"), new("TAR", ".tar"), new("TAR.GZ", ".tar.gz"), new("TAR.BZ2", ".tar.bz2", Codec: true),
        new("GZIP", ".gz", true), new("BZIP2", ".bz2", true, true), new("XZ", ".xz", true, true),
        new("ZSTD", ".zst", true, true), new("LZ4", ".lz4", true, true), new("BROTLI", ".br", true, true),
        new("CPIO", ".cpio"), new("ISO", ".iso"), new("CAB", ".cab"), new("7Z", ".7z"), new("RAR", ".rar")
    ];
    public ZipFormat[] Choices => Formats;
    public bool SevenZip => Formats.Single(f => f.Name == "7Z").Writable;
    public CompressionLevelChoice[] Levels { get; } = Enum.GetValues<CompressionLevelChoice>();
    public CompressionLevelChoice Level { get; set; } = CompressionLevelChoice.Optimal;
    [ObservableProperty] public partial ZipFormat Format { get; set; } = Formats[0];
    [ObservableProperty] public partial string Source { get; set; } = "";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(UseHeader), nameof(UsePassword), nameof(AlgorithmInfo))]
    public partial int Algorithm { get; set; }
    public bool UseHeader => Algorithm == 3;
    public bool UsePassword => Algorithm != 2;
    public bool EncryptHeader { get; set; } = true;
    public string DemoPassword => ZipFixtures.Password;
    public IObservable<string?> AlgorithmInfo => Language.Lookup(Algorithm switch
    {
        1 => "zip.encryption.sm4", 2 => "zip.encryption.sm2", 3 => "zip.encryption.seven", _ => "zip.encryption.aes"
    });

    public abstract Task ExecuteAsync(SampleContext context);

    protected ZipFixtures Prepare(SampleContext context)
    {
        Output.Reset();
        context.Step("zip.flow.assets", 0);
        return ZipFixtures.Prepare(context.Assets.Root, context.Token);
    }

    protected void Report(SampleContext context, string key, double start, double span, ArchiveProgress progress, long? length = null)
    {
        context.Token.ThrowIfCancellationRequested();
        var percent = progress.Percent ?? (length > 0 ? Math.Min(100, progress.BytesProcessed * 100d / length.Value) : 0);
        Output.Progress = progress;
        Output.Eta = progress.Eta ?? (length > 0 && progress.BytesPerSecond is > 0
            ? TimeSpan.FromSeconds(Math.Max(0, length.Value - progress.BytesProcessed) / progress.BytesPerSecond.Value) : null);
        context.Steps.Report(new(key, start + span * percent / 100, progress.BytesPerSecond));
    }

    protected void ShowResult(SampleContext context, string key, ArchiveResult result)
    {
        var summary = new ZipSummary(key, result);
        Output.Results = [.. Output.Results, summary];
        context.Log.Write($"{Language.Read(key)} · {summary.Counts}");
        foreach (var failure in result.Failures) context.Log.Write(failure.ToString());
        if (result.Aborted) throw new OperationCanceledException(context.Token);
        if (!result.Success) throw result.Failures[0].Exception;
    }
}
