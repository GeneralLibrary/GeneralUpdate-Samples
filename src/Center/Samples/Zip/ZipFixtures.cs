using System.Text;
using GeneralZip;
using ZipApi = GeneralZip.GeneralZip;

namespace Center.Samples.Zip;

public sealed class ZipFixtures(string root)
{
    private static readonly object Gate = new();
    public const string Password = "GeneralZip-Demo-2026";
    public string DirectoryPath => Path.Combine(root, "Data");
    public string TextFile => Path.Combine(DirectoryPath, "readme.txt");
    public string Mixed => Path.Combine(DirectoryPath, "data", "mixed.bin");
    public string Gbk => Path.Combine(root, "legacy.zip");
    public const string LegacyName = "中文文件名.txt";
    public string UnsafeArchive => Path.Combine(root, "rejection.zip");

    public static ZipFixtures Prepare(string assetRoot, CancellationToken token)
    {
        var fixtures = new ZipFixtures(Path.Combine(assetRoot, "GeneralZip"));
        lock (Gate)
        {
            token.ThrowIfCancellationRequested();
            var ready = Path.Combine(assetRoot, "GeneralZip", ".ready");
            if (File.Exists(ready)) return fixtures;
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            Directory.CreateDirectory(fixtures.DirectoryPath);
            using var source = typeof(ZipFixtures).Assembly.GetManifestResourceStream("GeneralZip.Fixtures.sample.zip")
                ?? throw new FileNotFoundException("GeneralZip.Fixtures.sample.zip");
            var result = ZipApi.Extract(source, fixtures.DirectoryPath, "ZIP",
                extraction: new() { OverwritePolicy = GeneralZip.Abstractions.OverwritePolicy.Overwrite }, cancellationToken: token);
            if (!result.Success) throw result.Failures[0].Exception;
            var nested = Directory.CreateDirectory(Path.Combine(fixtures.DirectoryPath, "data", "notes"));
            File.WriteAllText(Path.Combine(nested.FullName, LegacyName), "GeneralZip · 中文文件名");
            var data = new byte[2 * 1024 * 1024];
            new Random(42).NextBytes(data.AsSpan(data.Length / 2));
            File.WriteAllBytes(fixtures.Mixed, data);
            File.WriteAllText(Path.Combine(nested.FullName, "events.log"), string.Concat(Enumerable.Repeat("GeneralZip 2026\n", 65536)));
            using (var writer = GeneralZipWriter.CreateNew(fixtures.Gbk, o => o.EntryNameEncoding = Encoding.GetEncoding("GBK")))
            {
                writer.AddFile(fixtures.TextFile, LegacyName);
                writer.Finish(token);
            }
            // An empty test entry; extraction is checked only inside the disposable run directory.
            using (var writer = GeneralZipWriter.CreateNew(fixtures.UnsafeArchive))
            {
                writer.AddStream("../evil.txt", Stream.Null, 0);
                writer.Finish(token);
            }
            File.WriteAllText(ready, "");
            return fixtures;
        }
    }
}
