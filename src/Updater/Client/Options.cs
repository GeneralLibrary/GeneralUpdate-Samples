using GeneralUpdate.Core.Configuration;

namespace UpdaterClient;

/// <summary>Where to verify and which installation to update. Arguments win over variables.</summary>
internal sealed record Options(string InstallPath, string UpdateUrl, string? ReportUrl, string AppKey)
{
    public const string Usage =
        "Usage: Client --url <verification url> [--report <url>] [--key <appKey>] [--install <directory>]";

    public static Options Parse(string[] args)
    {
        // A program that starts the updater without arguments sets these once for its process tree.
        // The Upgrade process inherits them as well but only needs the installation directory.
        string? Value(string name, string? variable = null)
        {
            var index = Array.IndexOf(args, name);
            if (index < 0) return variable == null ? null : Environment.GetEnvironmentVariable(variable);
            if (index + 1 == args.Length || args[index + 1].StartsWith("--", StringComparison.Ordinal))
                throw new ArgumentException($"{name} needs a value.");
            return args[index + 1];
        }

        return new Options(
            Value("--install") ?? FindInstallation(),
            Value("--url", "GENERALUPDATE_UPDATEURL")
                ?? throw new ArgumentException("Pass --url or set GENERALUPDATE_UPDATEURL."),
            Value("--report", "GENERALUPDATE_REPORTURL"),
            Value("--key", "GENERALUPDATE_APPKEY")
                ?? throw new ArgumentException("Pass --key or set GENERALUPDATE_APPKEY."));
    }

    // The updater ships in a subdirectory of the installation, as updatePath in the manifest says.
    private static string FindInstallation()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory != null; directory = directory.Parent)
            if (File.Exists(Path.Combine(directory.FullName, ManifestInfo.FileName)))
                return directory.FullName;
        throw new ArgumentException(
            $"No {ManifestInfo.FileName} found above {AppContext.BaseDirectory}. Pass --install <directory>.");
    }
}
