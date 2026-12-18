using GeneralUpdate.Core.Download.Models;
using GeneralUpdate.Core.Download.Orchestrators;
using GeneralUpdate.Core.Download.Sources;

namespace Center.Samples;

/// <summary>Read PascalCase OSS records and fetch newer archives. See docs/core-execution-flow.md §1.</summary>
[SampleCode("Core/OssSample.cs")]
public sealed class OssSample : ISample
{
    public string Id => "oss";
    public Category Category => Category.Core;
    public Version MinimumLibraryVersion => new(11, 0);
    public bool RequiresServer => true;
    public string SwitchKey => "core.shared.checksum";

    public async Task ExecuteAsync(SampleContext context)
    {
        using var http = new HttpClient();
        var url = $"{context.ServerAddress}/oss/versions.json";
        context.Step("core.oss.read", 5);
        context.Log.Write(url);
        var source = new OssDownloadSource(http, url);
        var records = await source.ListAsync(context.Token);
        var version = Version.Parse(context.Parameter);
        var newer = records.Assets.Where(a => Version.Parse(a.Version) > version).ToArray();
        if (newer.Length == 0)
        {
            context.Step("core.shared.current", 100);
            return;
        }
        foreach (var asset in newer) context.Log.Write($"{asset.Version} · {asset.Url} · {asset.SHA256}");
        var downloader = new DefaultDownloadOrchestrator(http, new() { VerifyChecksum = context.Enabled });
        var progress = new InlineProgress<DownloadProgress>(p =>
            context.Step("core.shared.download", 15 + p.Percentage * .8, p.BytesDownloaded));
        var result = await downloader.ExecuteAsync(new DownloadPlan(newer, false), context.WorkPath,
            progress: progress, token: context.Token);
        foreach (var item in result.Results)
        {
            if (!item.Success) throw new IOException(item.ErrorMessage, item.Error);
            context.Log.Write(item.LocalPath);
        }
    }
}
