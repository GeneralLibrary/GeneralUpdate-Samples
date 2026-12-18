using GeneralUpdate.Drivelution.Abstractions;
using GeneralUpdate.Drivelution.Abstractions.Exceptions;
using GeneralUpdate.Drivelution.Core.Network;

namespace Center.Samples.Drivelution;

/// <summary>Mirror fallback, Range resume and a SHA256 check before the file is accepted. See docs/doc/Drivelution-flow.md §5.</summary>
[SampleCode("Drivelution/DownloadSample.cs")]
public sealed class DownloadSample() : DrivelutionSample("download", 2), ISample
{
    bool ISample.RequiresServer => true;
    string? ISample.ParameterKey => null;
    public string SwitchKey => "drivelution.download.stale";

    public override async Task ExecuteAsync(SampleContext context)
    {
        using var trace = Attach(context);
        var release = context.Assets.DriverV2;
        // The downloader refuses literal loopback addresses, so the embedded server is named instead.
        var home = new UriBuilder(context.ServerAddress) { Host = "localhost" }.Uri;
        var mirror = new Uri(home, $"File/Download/{release.Hash}/{Path.GetFileName(release.Path)}").ToString();
        var folder = Path.Combine(context.WorkPath, "downloads");
        var request = new NetworkDownloadRequest
        {
            // A fresh ticket makes the server cut the primary transfer off halfway on every run.
            Url = $"{mirror}?interrupt={Random.Shared.Next(1, int.MaxValue)}",
            MirrorUrls = [mirror],
            TargetDirectory = folder,
            Resume = true,
            // The previous release's hash stands in for a release record that was not updated.
            ExpectedSha256 = context.Enabled ? context.Assets.DriverV1.Hash : release.Hash
        };
        context.Step("drivelution.download.request", 5);
        context.Log.Write(request.Url);
        context.Log.Write($"MirrorUrls[0] {mirror}");
        var progress = new InlineProgress<double>(percent =>
            context.Step("drivelution.download.transfer", 10 + percent * .7, (long)(release.Size * percent / 100)));
        string file;
        try { file = await new HttpNetworkDownloader().DownloadAsync(request, progress, context.Token); }
        catch (InvalidOperationException error) when (context.Enabled && error.InnerException is DriverValidationException)
        {
            // The mirror completed the transfer, and the hash check still rejected the file.
            context.Step("drivelution.download.rejected", 90);
            Output.Notice = Language.Read("drivelution.download.mismatch");
            context.Log.Write(error.Message);
            // The partial file was deleted and nothing was accepted.
            if (Directory.Exists(folder) && Directory.GetFileSystemEntries(folder).Length != 0) throw new InvalidDataException(folder);
            return;
        }
        context.Step("drivelution.download.verify", 85);
        context.VerifyFile(file, release.Path);
        Output.Detail = $"{Path.GetFileName(file)} · {new FileInfo(file).Length:N0} B · {folder}";
    }
}
