using CommunityToolkit.Mvvm.ComponentModel;
using GeneralZip;
using GeneralZip.Abstractions;

namespace Center.Samples.Zip;

public sealed record ZipSummary(string Key, ArchiveResult Result)
{
    public IObservable<string?> Title => Language.Lookup(Key);
    public string Counts => $"Success={Result.Success} · ProcessedCount={Result.ProcessedCount} · SkippedCount={Result.SkippedCount} · FailedCount={Result.FailedCount} · Aborted={Result.Aborted}";
    public string Failures => string.Join(Environment.NewLine, Result.Failures);
}

public sealed record ZipCard(string Key, string Detail)
{
    public IObservable<string?> Title => Language.Lookup(Key);
    public IObservable<string?> Explanation => Language.Lookup($"{Key}info");
}

public sealed record Measurement(string Format, long Bytes, double Milliseconds, long SourceBytes)
{
    public double Ratio => (double)Bytes / SourceBytes;
}

public sealed record ZipEntry(string Path, IArchiveEntry Entry)
{
    public string Ratio => Entry.Size > 0 && Entry.CompressedSize >= 0
        ? ((double)Entry.CompressedSize / Entry.Size).ToString("P1") : "—";
    public string Crc => Entry.Crc32?.ToString("X8") ?? "—";
    public bool CanPreview => !Entry.IsDirectory && System.IO.Path.GetExtension(Entry.FullName) is ".txt" or ".csv" or ".log";
}

public sealed partial class ZipOutput : ObservableObject
{
    public Language Text => Language.Instance;
    [ObservableProperty] public partial ZipSummary[] Results { get; set; } = [];
    [ObservableProperty] public partial ZipCard[] Cards { get; set; } = [];
    [ObservableProperty, NotifyPropertyChangedFor(nameof(MaxBytes), nameof(MaxTime))]
    public partial Measurement[] Measurements { get; set; } = [];
    public double MaxBytes => Measurements.Select(m => (double)m.Bytes).DefaultIfEmpty(1).Max();
    public double MaxTime => Measurements.Select(m => m.Milliseconds).DefaultIfEmpty(1).Max();
    [ObservableProperty] public partial ZipEntry[] Entries { get; set; } = [];
    [ObservableProperty] public partial string Preview { get; set; } = "";
    [ObservableProperty] public partial string Detail { get; set; } = "";
    [ObservableProperty] public partial string Error { get; set; } = "";
    [ObservableProperty] public partial ArchiveProgress? Progress { get; set; }
    [ObservableProperty] public partial TimeSpan? Eta { get; set; }
    [ObservableProperty] public partial double? EntryPercent { get; set; }
    [ObservableProperty] public partial bool Rejected { get; set; }

    public void Reset()
    {
        Results = [];
        Cards = [];
        Measurements = [];
        Entries = [];
        Preview = Detail = Error = "";
        Progress = null;
        Eta = null;
        EntryPercent = null;
        Rejected = false;
    }

    public async Task PreviewAsync(ZipEntry item)
    {
        if (!item.CanPreview) return;
        using var reader = GeneralZipReader.Open(item.Path);
        var entry = reader.Entries.Single(e => e.FullName == item.Entry.FullName);
        using var stream = reader.OpenEntryStream(entry);
        using var text = new StreamReader(stream);
        var buffer = new char[4096];
        var count = await text.ReadBlockAsync(buffer);
        if (Entries.Contains(item)) Preview = $"{entry.FullName}\n{new string(buffer, 0, count)}";
    }
}
