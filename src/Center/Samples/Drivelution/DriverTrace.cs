using System.Diagnostics;
using System.Text.RegularExpressions;
using GeneralUpdate.Drivelution;
using Microsoft.Extensions.Logging;

namespace Center.Samples.Drivelution;

// Drivelution's tracer replaces every process-wide Trace listener when it first runs and then
// appends to a log file of its own. Keep the host's listeners, silence the built-in ones and
// relay each message to the sample log instead.
internal static partial class DriverTrace
{
    private static readonly object Gate = new();

    // Runs once, before anything calls into the library: from then on its messages reach the
    // sample log only, through the logger each run installs.
    public static void Adopt()
    {
        lock (Gate)
        {
            var listeners = Trace.Listeners.Cast<TraceListener>().ToArray();
            var flush = Trace.AutoFlush;
            // The first call runs the tracer's initializer first; its listeners leave with its file.
            GeneralTracer.SetTracingEnabled(false);
            GeneralTracer.Dispose();
            Trace.Listeners.AddRange(listeners);
            Trace.AutoFlush = flush;
        }
    }

    public static IDisposable Attach(ILogSink sink)
    {
        lock (Gate) GeneralTracer.SetExternalLogger(new Relay(sink));
        return new Detach();
    }

    private sealed class Detach : IDisposable
    {
        public void Dispose() => GeneralTracer.SetExternalLogger(null);
    }

    private sealed partial class Relay(ILogSink sink) : ILogger
    {
        // "[time] [LEVEL] Type.Method (Line N): message" is the tracer's format; the page stamps its own time.
        [GeneratedRegex(@"^\[[^\]]+\] \[(?<level>[A-Z]+)\] (?<source>\S+) \(Line [^:]*\): (?<message>.*)", RegexOptions.Singleline)]
        private static partial Regex Pattern();

        // Async methods report their state machine and lambdas their closure: name the method they were written in.
        [GeneratedRegex(@"<(?<name>[^>]+)>[bd]__\d+(?:_\d+)?")]
        private static partial Regex Generated();

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            var text = formatter(state, exception);
            var match = Pattern().Match(text);
            if (!match.Success)
            {
                sink.Write(text);
                return;
            }
            var source = match.Groups["source"].Value;
            var written = Generated().Match(source);
            if (written.Success) source = written.Groups["name"].Value;
            // The tracer reads its caller off the stack. Tiered JIT can inline an async method into the
            // runtime's builder, and that frame then names no method of the library at all.
            if (source.StartsWith("Async", StringComparison.Ordinal)) source = "";
            sink.Write($"{match.Groups["level"].Value} {(source.Length == 0 ? "" : source + ": ")}{match.Groups["message"].Value}");
        }
    }
}
