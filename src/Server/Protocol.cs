// GeneralUpdate.Core.Configuration.VersionEntry, OssVersionRecord, PushPayload and
// GeneralUpdate.Extension.Common.DTOs.ExtensionDTO: 11.0.0 (7c0e133).
// Use the public wire types directly. Diff these contracts before changing the feed version.
using GeneralUpdate.Core.Configuration;
using GeneralUpdate.Extension.Common.DTOs;

namespace ServerSample;

public record VerificationRequest(string? Version = null, int? AppType = null, string? AppKey = null,
    int? Platform = null, string? ProductId = null);

public record ReportRequest(int RecordId = 0, int Status = 0, int Type = 1);

internal sealed class OssPackage : OssVersionRecord
{
    public long Size { get; init; }
}

internal sealed class Protocol(DemoAssets assets)
{
    private int _nextId;
    public string Address { get; set; } = "";

    public VersionEntry Entry(VerificationRequest request, bool interrupt)
    {
        // A native program's product id selects its own release line; everything else shares the .NET sample app.
        var package = request.ProductId is { } product && assets.Native.TryGetValue(product, out var native) ? native : assets.V2;
        var id = Interlocked.Increment(ref _nextId);
        return new()
        {
            Name = Path.GetFileNameWithoutExtension(package.Path),
            Hash = package.Hash, Version = package.Version, Size = package.Size,
            RecordId = id, Format = ".zip", PackageType = 2,
            Url = $"{Address}/File/Download/{package.Hash}" + (interrupt ? $"?interrupt={id}" : ""),
            AppType = request.AppType ?? (int)AppType.Client, Platform = request.Platform,
            ProductId = request.ProductId, ReleaseDate = File.GetLastWriteTimeUtc(package.Path),
            IsForcibly = false, IsFreeze = false, UrlExpireTimeUtc = DateTime.UtcNow.AddDays(1)
        };
    }

    public PushPayload Push()
    {
        var entry = Entry(new(AppType: (int)AppType.Upgrade), false);
        return new()
        {
            RecordId = entry.RecordId, AppType = entry.AppType, PackageType = entry.PackageType,
            Name = entry.Name, Url = entry.Url, Version = entry.Version, Format = entry.Format,
            Hash = entry.Hash, Size = assets.V2.Size, ReleaseDate = entry.ReleaseDate
        };
    }

    public ExtensionDTO Extension(Package package) => new()
    {
        Id = DemoAssets.PluginId, Name = DemoAssets.PluginId, DisplayName = DemoAssets.PluginId,
        Version = package.Version, FileSize = package.Size, Hash = package.Hash, Format = ".zip",
        DownloadUrl = $"{Address}/Extension/Download/{DemoAssets.PluginId}@{package.Version}",
        Status = true, IsCompatible = true, UploadTime = File.GetLastWriteTimeUtc(package.Path)
    };
}
