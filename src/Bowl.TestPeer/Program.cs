using System.Globalization;
using System.Runtime.InteropServices;

// Adapted from GeneralLibrary/Bowl tests/Bowl.TestPeer (Apache-2.0): retain the
// delayed exit and READY/GO handshake, without the test supervisor's recovery IPC.
var wait = args is ["--wait", ..];
var command = wait ? args[1..] : args;
var delay = 2;
var exitCode = 0;
switch (command)
{
    case ["--crash-after", var seconds] when int.TryParse(seconds, CultureInfo.InvariantCulture, out delay)
        && delay is >= 1 and <= 60:
        break;
    case ["--exit-ok"]:
        break;
    case ["--crash-exitcode", var code] when int.TryParse(code, CultureInfo.InvariantCulture, out exitCode)
        && exitCode != 0:
        break;
    default:
        Console.Error.WriteLine("[--wait] (--crash-after <1..60> | --exit-ok | --crash-exitcode <nonzero>)");
        return 2;
}

if (wait)
{
    Console.WriteLine("READY");
    if (await Console.In.ReadLineAsync() != "GO") return 3;
}

// Keep a small, deterministic managed payload resident for the size comparison.
var payload = new byte[16 * 1024 * 1024];
Array.Fill(payload, (byte)42);
await Task.Delay(TimeSpan.FromSeconds(delay));
GC.KeepAlive(payload);
if (command[0] == "--crash-after")
{
    // On Windows Environment.FailFast may terminate without a second-chance
    // exception. Use the OS fail-fast primitive so ProcDump -e can observe it.
    if (OperatingSystem.IsWindows()) RaiseFailFastException(0, 0, 0);
    Environment.FailFast("Bowl.TestPeer");
}
return exitCode;

[DllImport("kernel32.dll")]
static extern void RaiseFailFastException(nint exceptionRecord, nint contextRecord, uint flags);
