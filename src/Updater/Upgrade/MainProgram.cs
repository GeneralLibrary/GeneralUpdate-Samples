using System.Diagnostics;
using System.ComponentModel;
using GeneralUpdate.Core.Configuration;

namespace UpdaterUpgrade;

/// <summary>The program an installation directory is for, and the processes running it.</summary>
public static class MainProgram
{
    public sealed record Target(string Directory, string FileName)
    {
        public string Path => System.IO.Path.Combine(Directory, FileName);
        public override string ToString() => FileName;
    }

    public static Target Locate(string installPath)
    {
        var manifest = ManifestInfo.Load(Path.Combine(installPath, ManifestInfo.FileName))
            ?? throw new FileNotFoundException($"{ManifestInfo.FileName} is missing from {installPath}.");
        return new(Path.GetFullPath(installPath), manifest.MainAppName);
    }

    // Matched by executable path, not only by name: another copy of the program may be running.
    public static List<Process> Find(Target target) =>
    [
        .. Process.GetProcessesByName(Path.GetFileNameWithoutExtension(target.FileName))
            .Where(process => IsRunning(process, target))
    ];

    private static bool IsRunning(Process process, Target target)
    {
        try
        {
            return string.Equals(process.MainModule?.FileName, target.Path,
                OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
        }
        // Exited meanwhile, or started by another account.
        catch (Exception error) when (error is InvalidOperationException or Win32Exception)
        {
            return false;
        }
    }
}
