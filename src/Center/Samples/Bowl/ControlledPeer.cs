using System.Diagnostics;

namespace Center.Samples.Bowl;

internal sealed class ControlledPeer(string directory, string[] command) : IAsyncDisposable
{
    private readonly Process _process = new();
    private bool _started;
    private bool _waiting;
    public int Id => _process.Id;
    public int? ExitCode => _process.HasExited ? _process.ExitCode : null;

    public async Task StartAsync(CancellationToken token)
    {
        var file = OperatingSystem.IsWindows() ? "Bowl.TestPeer.exe" : "Bowl.TestPeer";
        var start = new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, file))
        {
            WorkingDirectory = directory,
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            CreateNoWindow = true,
            ArgumentList = { "--wait" }
        };
        foreach (var argument in command) start.ArgumentList.Add(argument);
        _process.StartInfo = start;
        token.ThrowIfCancellationRequested();
        _started = _process.Start();
        if (!_started || await _process.StandardOutput.ReadLineAsync(token).AsTask()
                .WaitAsync(TimeSpan.FromSeconds(10), token) != "READY")
            throw new InvalidOperationException(Language.Read("bowl.normal.peerError"));
        _waiting = true;
    }

    public Task ReleaseAsync()
    {
        _waiting = false;
        return _process.StandardInput.WriteLineAsync("GO");
    }

    public async ValueTask DisposeAsync()
    {
        using (_process)
        {
            if (!_started) return;
            if (!_process.HasExited)
            {
                if (_waiting) _process.StandardInput.Close();
                else _process.Kill(entireProcessTree: true);
            }
            await _process.WaitForExitAsync();
        }
    }
}
