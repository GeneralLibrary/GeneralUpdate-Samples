using System.IO.Compression;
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

public sealed record DemoAssets(string Root, Package V1, Package V2, Package Patch, Package PluginV1, Package PluginV2,
    Package DriverV1, Package DriverV2, IReadOnlyDictionary<string, Package> Native)
{
    public const string PluginId = "HelloPlugin";
    public const string DriverName = "generalupdatedemo";
    public const string DriverHardwareId = @"USB\VID_1209&PID_7331";
    public static string Fixtures => Path.Combine(AppContext.BaseDirectory, "Fixtures");
    public static string Source => Path.Combine(Fixtures, "v1.0.0.0");
    public static string Target => Path.Combine(Fixtures, "v2.0.0.0");
    /// <summary>Product ids of the Rust, Go and C++ programs. Each names a folder under Fixtures/native.</summary>
    public static readonly string[] NativeProducts = ["rust", "go", "cpp"];
    public static string NativePublished(string product, string version) => Path.Combine(Fixtures, "native", product, version);
    public string DriverV1Directory => Path.GetDirectoryName(DriverV1.Path)!;
    public string DriverV2Directory => Path.GetDirectoryName(DriverV2.Path)!;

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
        var driverV1 = WriteDriver(Path.Combine(root, "driver", "1.0.0.0"), DriverName, "1.0.0", "01/15/2026", DriverHardwareId);
        var driverV2 = WriteDriver(Path.Combine(root, "driver", "2.0.0.0"), DriverName, "2.0.0", "03/02/2026", DriverHardwareId);
        // The published files of the Rust, Go and C++ programs, one full package per language. A checkout
        // without them (see src/native/build.ps1) still serves every other sample.
        var native = NativeProducts.Where(product => Directory.Exists(NativePublished(product, v2.Version)))
            .ToDictionary(product => product,
                product => Zip(NativePublished(product, v2.Version), $"native-{product}-v2", v2.Version), StringComparer.Ordinal);
        var assets = new DemoAssets(root, v1, v2, Package.FromFile(patch, v2.Version), Plugin("1.0.0"), Plugin("2.0.0"),
            driverV1, driverV2, native);
        await assets.WriteManifestAsync("", token);
        return assets;
    }

    /// <summary>
    /// Writes a driver package for the Drivelution samples and describes its driver file: an INF package on
    /// Windows (the catalog and binary are placeholders), a self-contained .deb on Linux. Nothing in it installs.
    /// </summary>
    public static Package WriteDriver(string directory, string name, string version, string releaseDate, string hardwareId)
    {
        Directory.CreateDirectory(directory);
        if (!OperatingSystem.IsLinux())
        {
            var file = Path.Combine(directory, name + ".inf");
            File.WriteAllText(file, string.Join("\r\n",
                "[Version]",
                "Signature = \"$Windows NT$\"",
                "Class = System",
                "ClassGuid = {4D36E97D-E325-11CE-BFC1-08002BE10318}",
                "Provider = %Provider%",
                $"CatalogFile = {name}.cat",
                $"DriverVer = {releaseDate},{version}",
                "",
                "[Strings]",
                "Provider = \"GeneralUpdate Samples\"",
                "Manufacturer = \"GeneralUpdate Samples\"",
                $"DeviceDesc = \"{name} sample device\"",
                "",
                "[Manufacturer]",
                "%Manufacturer% = Standard, NTamd64",
                "",
                "[Standard.NTamd64]",
                $"%DeviceDesc% = {name}_Install, {hardwareId}",
                "",
                $"[{name}_Install.NT]",
                "DriverDesc = %DeviceDesc%",
                $"HardwareId = {hardwareId}") + "\r\n");
            var noise = new byte[4096];
            new Random(7).NextBytes(noise);
            File.WriteAllBytes(Path.Combine(directory, name + ".cat"), noise);
            Directory.CreateDirectory(Path.Combine(directory, "x64"));
            File.WriteAllBytes(Path.Combine(directory, "x64", name + ".sys"), noise);
            return Package.FromFile(file, version);
        }
        // Named the Debian way: package, version, architecture.
        var package = Path.Combine(directory, $"{name}_{version}_all.deb");
        File.WriteAllBytes(package, Deb(name, version));
        return Package.FromFile(package, version);
    }

    // The smallest .deb dpkg-deb reads: an ar archive holding debian-binary, control.tar.gz and data.tar.gz.
    private static byte[] Deb(string name, string version)
    {
        var control = string.Join('\n', $"Package: {name}", $"Version: {version}", "Section: kernel", "Priority: optional",
            "Architecture: all", "Maintainer: GeneralUpdate Samples <samples@generalupdate.invalid>",
            $"Description: {name} sample driver", " Placeholder package for the Drivelution samples.") + "\n";
        return Ar(
            ("debian-binary", "2.0\n"u8.ToArray()),
            ("control.tar.gz", TarGzip(("./", null), ("./control", Encoding.UTF8.GetBytes(control)))),
            ("data.tar.gz", TarGzip(("./", null), ($"./usr/share/{name}/", null),
                ($"./usr/share/{name}/README", "The sample never installs this package.\n"u8.ToArray()))));
    }

    // Members are padded to an even size; the blank fields match what dpkg-deb itself writes.
    private static byte[] Ar(params (string Name, byte[] Data)[] members)
    {
        var archive = new MemoryStream();
        archive.Write("!<arch>\n"u8);
        foreach (var (member, data) in members)
        {
            // name(16) mtime(12) uid(6) gid(6) mode(8) size(10) magic(2)
            const string mode = "100644  ";
            archive.Write(Encoding.ASCII.GetBytes($"{member.PadRight(16)}{new string(' ', 12)}{"0".PadRight(6)}{"0".PadRight(6)}" +
                $"{mode}{data.Length.ToString().PadRight(10)}`\n"));
            archive.Write(data);
            if (data.Length % 2 == 1) archive.Write("\n"u8);
        }
        return archive.ToArray();
    }

    private static byte[] TarGzip(params (string Name, byte[]? Data)[] entries)
    {
        var tar = new MemoryStream();
        foreach (var (path, data) in entries)
        {
            var header = new byte[512];
            void Put(int offset, string text) => Encoding.ASCII.GetBytes(text).CopyTo(header, offset);
            Put(0, path);
            Put(100, "0000644\0");
            Put(108, "0000000\0");
            Put(116, "0000000\0");
            Put(124, Convert.ToString(data?.Length ?? 0, 8).PadLeft(11, '0') + "\0");
            Put(136, "00000000000\0");
            header[156] = (byte)(data == null ? '5' : '0');
            Put(257, "ustar\0" + "00");
            // The checksum counts the header with its own field as eight spaces, which is still all zero here.
            Put(148, Convert.ToString(header.Sum(b => b) + 8 * ' ', 8).PadLeft(6, '0') + "\0 ");
            tar.Write(header);
            if (data is not { } bytes) continue;
            tar.Write(bytes);
            tar.Write(new byte[(512 - bytes.Length % 512) % 512]);
        }
        tar.Write(new byte[1024]);
        var gzip = new MemoryStream();
        using var compressor = new GZipStream(gzip, CompressionLevel.SmallestSize, leaveOpen: true);
        compressor.Write(tar.ToArray());
        compressor.Dispose();
        return gzip.ToArray();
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
