using GeneralUpdate.Core.Models;
using GeneralUpdate.Core.FileSystem;
using GeneralUpdate.Core.Pipeline;
using GeneralUpdate.Differential.Differ;
using ServerSample;

namespace Center.Samples;

/// <summary>Apply a directory delta with per-file progress. See tests/DifferentialTest/Pipeline/DiffPipelineTests.cs.</summary>
[SampleCode("Differential/DirectorySample.cs")]
public sealed class DirectorySample : ISample
{
    public string Id => "directory";
    public Category Category => Category.Differential;
    public Version MinimumLibraryVersion => new(10, 6);
    public bool RequiresServer => false;
    public string SwitchKey => "differential.directory.parallel";

    public async Task ExecuteAsync(SampleContext context)
    {
        var patch = Path.Combine(context.WorkPath, "patch");
        var app = Path.Combine(context.WorkPath, "app");
        DemoAssets.CopyDirectory(DemoAssets.Source, app);
        var pipeline = new DiffPipelineBuilder().UseDiffer(new BsdiffDiffer())
            .WithParallelism(context.Enabled ? 4 : 1).WithStopOnFirstError().Build();
        IProgress<DiffProgress> Progress(string key, double start) => new InlineProgress<DiffProgress>(p =>
        {
            context.Step(key, start + p.Percentage * .4);
            context.Log.Write($"{p.Completed}/{p.Total} · {p.CurrentFile} {p.Error}");
        });
        context.Step("differential.shared.clean", 5);
        // A previous Bootstrap installs a process-wide matcher that excludes .json application data.
        var previous = StorageManager.BlackMatcher;
        try
        {
            StorageManager.BlackMatcher = null;
            await pipeline.CleanAsync(DemoAssets.Source, DemoAssets.Target, patch, Progress("differential.shared.clean", 5), context.Token);
        }
        finally { StorageManager.BlackMatcher = previous; }
        context.Step("differential.shared.dirty", 50);
        await pipeline.DirtyAsync(app, patch, Progress("differential.shared.dirty", 50), context.Token);
        var bytes = Directory.EnumerateFiles(app, "*", SearchOption.AllDirectories).Sum(path => new FileInfo(path).Length);
        context.Step("differential.shared.compare", 95, bytes);
        foreach (var expected in Directory.EnumerateFiles(DemoAssets.Target, "*", SearchOption.AllDirectories))
            context.VerifyFile(Path.Combine(app, Path.GetRelativePath(DemoAssets.Target, expected)), expected);
        if (File.Exists(Path.Combine(app, "old_feature.dat"))) throw new InvalidDataException("old_feature.dat");
    }
}
