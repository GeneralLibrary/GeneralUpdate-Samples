using GeneralUpdate.Core.Configuration;
using ServerSample;

namespace Center.Samples;

// Only fixture setup and assertions live here. Each sample configures and launches Core itself.
internal static class DemoInstall
{
    public static string Prepare(SampleContext context)
    {
        var version = Version.Parse(context.Parameter).ToString();
        var install = Path.Combine(context.WorkPath, "app");
        DemoAssets.CopyDirectory(DemoAssets.Source, install);
        new ManifestInfo { ClientVersion = version, UpgradeClientVersion = version }
            .Save(Path.Combine(install, ManifestInfo.FileName));
        context.Log.Write($"{install} · {version}");
        return install;
    }

    public static void Check(SampleContext context, string install, Exception? error)
    {
        context.Token.ThrowIfCancellationRequested();
        if (error != null) throw new InvalidOperationException(error.Message, error);
        if (Version.Parse(context.Parameter) >= Version.Parse(context.Assets.V2.Version))
        {
            context.Step("core.shared.current", 100);
            return;
        }
        context.Step("core.shared.applied", 95);
        foreach (var file in Directory.EnumerateFiles(DemoAssets.Target, "*", SearchOption.AllDirectories))
            context.VerifyFile(Path.Combine(install, Path.GetRelativePath(DemoAssets.Target, file)), file);
    }
}
