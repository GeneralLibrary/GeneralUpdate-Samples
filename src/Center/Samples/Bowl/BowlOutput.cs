using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using GeneralUpdate.Bowl;

namespace Center.Samples.Bowl;

public sealed partial class BowlOutput(bool compare) : ObservableObject
{
    public Language Text => Language.Instance;
    public bool Compare => compare;
    [ObservableProperty] public partial BowlTools Tools { get; set; } = BowlTools.Probe();
    [ObservableProperty] public partial BowlRun[] Runs { get; set; } = [];
}

public sealed partial class BowlRun(DumpType type) : ObservableObject
{
    public Language Text => Language.Instance;
    public DumpType Type => type;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(ResultText))] public partial BowlResult? Result { get; set; }
    [ObservableProperty, NotifyPropertyChangedFor(nameof(CrashText))] public partial CrashInfo? Crash { get; set; }
    public string? ResultText => Result?.ToString();
    public string? CrashText => Crash?.ToString();
    [ObservableProperty] public partial int? PeerExitCode { get; set; }
    [ObservableProperty] public partial Evidence[] Files { get; set; } = [];
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Size))] public partial long? DumpBytes { get; set; }
    public string Size => DumpBytes is { } bytes ? $"{bytes:N0} B" : "—";
    [ObservableProperty] public partial IObservable<string?>? Notice { get; set; }
}

public sealed record Evidence(string Name, long Bytes, string? Preview)
{
    [DllImport("kernel32.dll")]
    private static extern int GetOEMCP();

    public static Evidence Read(string path)
    {
        var file = new FileInfo(path);
        string? preview = null;
        if (file.Extension == ".json")
        {
            using var document = JsonDocument.Parse(File.ReadAllBytes(path));
            preview = JsonSerializer.Serialize(document.RootElement, new JsonSerializerOptions { WriteIndented = true });
        }
        else if (file.Extension == ".txt")
        {
            var encoding = OperatingSystem.IsWindows() && file.Name is ("driverInfo.txt" or "systeminfo.txt")
                ? CodePagesEncodingProvider.Instance.GetEncoding(GetOEMCP())
                : null;
            using var reader = new StreamReader(path, encoding ?? Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
            var buffer = new char[4096];
            var count = reader.ReadBlock(buffer, 0, buffer.Length);
            preview = new string(buffer, 0, count) + (reader.Peek() >= 0 ? "…" : "");
        }
        else if (file.Extension == ".evtx")
        {
            using var stream = file.OpenRead();
            Span<byte> header = stackalloc byte[32];
            preview = $"{file.LastWriteTime:G}\n{Convert.ToHexString(header[..stream.Read(header)])}";
        }
        return new(file.Name, file.Length, preview);
    }
}
