using System.Diagnostics;
using System.Reflection;
using System.Security.Cryptography;
using ServerSample;

namespace Center.Samples;

public enum Category { Core, Differential, Extension, Bowl, Zip, Drivelution, Native }

// Points the "View code" dialog at the source files embedded alongside the sample.
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class SampleCodeAttribute(params string[] files) : Attribute
{
    public string[] Files => files;
    public string File => files[0];
}

public static class SampleSource
{
    public static string FileName(ISample sample) => Files(sample)[0];

    // The files of the attribute first, then whatever else the sample brings into view.
    public static IReadOnlyList<string> Files(ISample sample) =>
        sample.GetType().GetCustomAttribute<SampleCodeAttribute>()?.Files.Concat(sample.RelatedSources).ToArray()
        ?? throw new InvalidOperationException($"{sample.GetType().Name} has no {nameof(SampleCodeAttribute)}");

    // Sample files are embedded as Center.Samples.<category>.<file>.
    public static string Load(ISample sample, string? file = null)
    {
        var name = "Center.Samples." + (file ?? FileName(sample)).Replace('/', '.').Replace('\\', '.');
        using var stream = typeof(ISample).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"Embedded source '{name}' is missing");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}

public interface ISample
{
    string Id { get; }
    Category Category { get; }
    string Key => $"{Category.ToString().ToLowerInvariant()}.{Id}";
    string Title => $"{Key}.title";
    Version MinimumLibraryVersion { get; }
    bool RequiresServer { get; }
    int Order => 100;
    string? SwitchKey => null;
    // Sources "View code" lists after the sample's own: what the sample starts besides libraries.
    IReadOnlyList<string> RelatedSources => Array.Empty<string>();
    string? ParameterKey => RequiresServer ? "shell.sample.version" : null;
    string DefaultParameter => "1.0.0.0";
    object? Options => null;
    object? Output => null;
    Task ExecuteAsync(SampleContext context);
}

public static class SampleCatalog
{
    public static IReadOnlyList<ISample> Discover() =>
        typeof(ISample).Assembly.GetTypes()
            .Where(t => t.IsClass && !t.IsAbstract && typeof(ISample).IsAssignableFrom(t))
            .Select(t => (ISample)Activator.CreateInstance(t)!)
            .OrderBy(s => s.Category).ThenBy(s => s.Order).ThenBy(s => s.Id, StringComparer.Ordinal).ToArray();

    public static string LibraryName(Category category) => category switch
    {
        Category.Zip => "GeneralZip",
        // The two updater processes are built on Core.
        Category.Native => "GeneralUpdate.Core",
        _ => $"GeneralUpdate.{category}"
    };

    public static Version LibraryVersion(Category category) => Assembly.Load(LibraryName(category)).GetName().Version!;
}

public interface ILogSink
{
    void Write(string message);
}

public record SampleStep(string Key, double Percent, double? BytesPerSecond = null,
    string? Detail = null, bool Highlight = false);

public sealed record SampleContext(ILogSink Log, IProgress<SampleStep> Steps, string ServerAddress,
    DemoAssets Assets, string WorkPath, CancellationToken Token, string Parameter, bool Enabled,
    IReadOnlyDictionary<int, ReportRequest> Reports)
{
    private readonly Stopwatch _elapsed = Stopwatch.StartNew();

    public void Step(string key, double percent, long? bytes = null)
    {
        Token.ThrowIfCancellationRequested();
        Steps.Report(new(key, percent, bytes / Math.Max(_elapsed.Elapsed.TotalSeconds, 0.001)));
    }

    public static string Hash(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexStringLower(SHA256.HashData(stream));
    }

    public void VerifyFile(string actual, string expected)
    {
        var hash = Hash(actual);
        Log.Write($"SHA256 {Path.GetFileName(actual)} = {hash}");
        if (hash != Hash(expected)) throw new InvalidDataException(actual);
    }
}

// IProgress<T> callbacks must finish before the next stage starts, even off the UI thread.
public sealed class InlineProgress<T>(Action<T> report) : IProgress<T>
{
    public void Report(T value) => report(value);
}
