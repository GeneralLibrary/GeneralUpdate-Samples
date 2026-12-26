using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using Avalonia.Controls;
using Avalonia.Threading;
using Center.Samples;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Center.ViewModels;

public sealed partial class LogBuffer(string title = "shell.sample.logs") : ObservableObject, ILogSink
{
    public IObservable<string?> Title { get; } = Language.Lookup(title);
    [ObservableProperty] public partial string Text { get; private set; } = "";
    private readonly ConcurrentQueue<string> _pending = new();
    private int _scheduled;

    public void Clear() => Text = "";

    public void Write(string message)
    {
        _pending.Enqueue($"{DateTime.Now:HH:mm:ss.fff}  {message}{Environment.NewLine}");
        if (Dispatcher.UIThread.CheckAccess()) Flush();
        else if (Interlocked.Exchange(ref _scheduled, 1) == 0) Dispatcher.UIThread.Post(Flush);
    }

    private void Flush()
    {
        Interlocked.Exchange(ref _scheduled, 0);
        if (_pending.IsEmpty) return;
        var lines = new System.Text.StringBuilder(Text);
        while (_pending.TryDequeue(out var line)) lines.Append(line);
        Text = lines.Length > 64000 ? lines.ToString(lines.Length - 64000, 64000) : lines.ToString();
    }
}

public sealed partial class TimelineItem(string key, string? detail = null, bool highlight = false) : ObservableObject
{
    public string Key => key;
    public string? Detail => detail;
    public bool Highlight => highlight;
    public IObservable<string?> Title { get; } = Language.Lookup(key);
    [ObservableProperty] public partial bool Active { get; set; } = true;
    [ObservableProperty] public partial bool Failed { get; set; }
    [ObservableProperty] public partial bool Done { get; set; }
}

public sealed partial class SamplePage(ISample sample, ShellViewModel shell) : ObservableObject
{
    public ISample Sample => sample;
    public ShellViewModel Shell => shell;
    public Language Text => Language.Instance;
    public IObservable<string?> Title { get; } = Language.Lookup(sample.Title);
    // Sidebar icon of this page as SVG path data. The nav template renders it as a stroked Path
    // whose color the nav theme sets for the normal and the selected state; no color is set here.
    public string Icon { get; } = Icons.ForCategory(sample.Category);
    public IObservable<string?> Description { get; } = Language.Lookup($"{sample.Key}.description");
    public IObservable<string?>? SwitchLabel { get; } = sample.SwitchKey is { } toggle ? Language.Lookup(toggle) : null;
    public IObservable<string?>? ParameterLabel { get; } = sample.ParameterKey is { } key ? Language.Lookup(key) : null;
    public bool HasSwitch => SwitchLabel != null;
    public bool HasParameter => ParameterLabel != null;
    public bool HasOutput => sample.Output != null;
    [ObservableProperty] public partial bool ShowOutput { get; set; } = sample.Output != null;
    public string VersionLabel => $"{SampleCatalog.LibraryName(Sample.Category)}  {LibraryVersion.ToString(3)}";
    public Version LibraryVersion { get; } = SampleCatalog.LibraryVersion(sample.Category);
    public bool Unsupported => LibraryVersion < Sample.MinimumLibraryVersion;
    public ObservableCollection<TimelineItem> Timeline { get; } = [];
    public LogBuffer Log { get; } = new();
    [ObservableProperty] public partial bool Selected { get; set; }
    [ObservableProperty] public partial bool Enabled { get; set; } = true;
    [ObservableProperty] public partial string Parameter { get; set; } = sample.DefaultParameter;
    // The directory this run works in: every file the sample touches is below it. Set per run.
    [ObservableProperty] public partial string? WorkPath { get; set; }
    [ObservableProperty] public partial string Address { get; set; } = "";
    [ObservableProperty] public partial double Percent { get; set; }
    [ObservableProperty] public partial string Speed { get; set; } = "—";
    [ObservableProperty] public partial bool Running { get; set; }

    public void Reset()
    {
        Log.Clear();
        Timeline.Clear();
        Percent = 0;
        Speed = "—";
        Running = true;
        ShowOutput = HasOutput;
        Show(new("shell.sample.prepare", 0));
    }

    public void Show(SampleStep step)
    {
        Percent = Math.Clamp(step.Percent, 0, 100);
        if (step.BytesPerSecond is { } speed) Speed = $"{speed / 1024:N1} KiB/s";
        if (Timeline.LastOrDefault() is { } last)
        {
            if (last.Key == step.Key && last.Detail == step.Detail) return;
            last.Active = false;
            last.Done = true;
        }
        Timeline.Add(new(step.Key, step.Detail, step.Highlight));
        Log.Write(step.Detail == null ? Language.Read(step.Key) : $"{Language.Read(step.Key)} · {step.Detail}");
    }

    public void Finish(string key, Exception? error = null)
    {
        var last = Timeline[^1];
        last.Active = false;
        last.Failed = error != null;
        last.Done = key == "shell.sample.complete";
        if (last.Done) Percent = 100;
        Timeline.Add(new(key) { Active = false, Failed = last.Failed, Done = last.Done });
        Log.Write(error == null ? Language.Read(key) : $"{Language.Read(key)} · {error}");
        Running = false;
    }
}
