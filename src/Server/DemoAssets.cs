using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using GeneralUpdate.Core.Compress;
using GeneralUpdate.Core.Configuration;
using GeneralUpdate.Differential.Differ;

namespace ServerSample;

public sealed record Package(string Path, string Version, string Hash, long Size)
{
    public static Package FromFile(string path, string version)
    {
        using var stream = File.OpenRead(path);
        return new(path, version, Convert.ToHexStringLower(SHA256.HashData(stream)), stream.Length);
    }
}

public sealed record DemoAssets(string Root, Package V1, Package V2, Package Patch, Package PluginV1, Package PluginV2)
{
    public const string PluginId = "HelloPlugin";
    public static string Fixtures => Path.Combine(AppContext.BaseDirectory, "Fixtures");
    public static string Source => Path.Combine(Fixtures, "v1.0.0.0");
    public static string Target => Path.Combine(Fixtures, "v2.0.0.0");

    public static async Task<DemoAssets> GenerateAsync(string root, CancellationToken token)
    {
        Directory.CreateDirectory(root);
        Package Zip(string folder, string name, string version)
        {
            token.ThrowIfCancellationRequested();
            var path = Path.Combine(root, name + ".zip");
            CompressProvider.Compress(Format.Zip, folder, path, false, Encoding.UTF8);
            return Package.FromFile(path, version);
        }

        Package Plugin(string version)
        {
            var name = $"{PluginId}_{version}";
            var folder = Directory.CreateDirectory(Path.Combine(root, name)).FullName;
            File.Copy(Path.Combine(Fixtures, PluginId + ".dll"), Path.Combine(folder, PluginId + ".dll"));
            File.WriteAllText(Path.Combine(folder, "manifest.json"),
                JsonSerializer.Serialize(new { Id = PluginId, Name = PluginId, Version = version }));
            return Zip(folder, name, version);
        }

        var v1 = Zip(Source, "app-v1", "1.0.0.0");
        var next = Path.Combine(root, "v2");
        CopyDirectory(Target, next);
        // Keep the transfer large enough for a real interruption even on loopback.
        var payload = new byte[512 * 1024];
        new Random(42).NextBytes(payload);
        await File.WriteAllBytesAsync(Path.Combine(next, "payload.dat"), payload, token);
        var v2 = Zip(next, "app-v2", "2.0.0.0");
        var patch = Path.Combine(root, "appdata.patch");
        await new BsdiffDiffer().CleanAsync(Path.Combine(Source, "appdata.json"),
            Path.Combine(Target, "appdata.json"), patch, token);
        var assets = new DemoAssets(root, v1, v2, Package.FromFile(patch, v2.Version), Plugin("1.0.0"), Plugin("2.0.0"));
        await assets.WriteManifestAsync("", token);
        return assets;
    }

    public static void CopyDirectory(string source, string target)
    {
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            var destination = Path.Combine(target, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            File.Copy(file, destination);
        }
    }

    public string ManifestPath => Path.Combine(Root, "versions.json");

    // Bind the absolute URLs only after Kestrel has selected the actual port.
    internal Task WriteManifestAsync(string address, CancellationToken token) =>
        File.WriteAllTextAsync(ManifestPath, JsonSerializer.Serialize(new[] { V1, V2 }.Select(p => new OssPackage
        {
            PacketName = Path.GetFileNameWithoutExtension(p.Path), Hash = p.Hash, Size = p.Size, Version = p.Version,
            Url = $"{address}/File/Download/{p.Hash}", PubTime = File.GetLastWriteTimeUtc(p.Path), Format = ".zip"
        })), token);
}
