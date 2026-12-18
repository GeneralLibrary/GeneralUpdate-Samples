---
sidebar_position: 1
title: Bowl Quickstart
---

# Bowl Quickstart

:::tip 🤖 One-click AI agent integration
Copy the prompt below and paste it into your AI coding assistant (Cursor, Claude Code, GitHub Copilot, etc.) to have it integrate Bowl into your project following the official docs:

```text
Please integrate the Bowl crash-guard component into my .NET desktop project (NuGet package: GeneralUpdate.Bowl; namespace GeneralUpdate.Bowl; library target netstandard2.0; Windows fully supported, Linux supported on deb/rpm distros). Strictly follow these facts from the official docs — do not invent other APIs:

1. Bowl is a startup guard, NOT an update component: after an upgrade, it monitors the target process for crashes during startup, captures a Dump, writes a failure report, and can automatically restore the backup (rollback). It must run as the LAST step of the upgrade flow, after files have been replaced.
2. Entry point: var context = new BowlContext { ... }.Normalize(); BowlResult result = await new BowlBootstrap().LaunchAsync(context, CancellationToken.None); (the entry class was renamed Bowl → BowlBootstrap in 10.5.0-rc.1).
3. Required BowlContext fields: ProcessNameOrId (monitored process name or PID), DumpFileName (e.g. "{version}_fail.dmp"), FailFileName (e.g. "{version}_fail.json"), TargetPath (app install root), FailDirectory (e.g. {TargetPath}/fail/{version}); recommended: BackupDirectory (must exist when AutoRestore = true).
4. Key options: WorkModel = "Upgrade" (crash → auto-restore the backup and mark UpgradeFail) or "Normal" (capture only, no restore); DumpType.Full / Mini / Heap (Mini recommended for production); TimeoutMs (default 30000, MUST exceed the app's normal startup time); AutoRestore (default false, set true in upgrade mode); ExtendedField (usually the version).
5. Crash callback: OnCrash = async (info, ct) => { ... } where CrashInfo exposes DumpFilePath, CrashReportPath, Version, ExitCode; callback exceptions are logged and never block recovery.
6. Result handling: BowlResult exposes Success, DumpCaptured, Restored, DumpFilePath, CrashReportPath, ExitCode.

When done, output: the complete integration code (upgrade-guard scenario with AutoRestore = true and a crash-report upload callback), and explain where Bowl sits in the upgrade flow.
Official docs: https://www.justerzhu.cn/en/bowl/quickstart/Bowl%20cookbook
```
:::

This quickstart is for first-time Bowl users. Bowl (NuGet package `GeneralUpdate.Bowl`) is a **startup-guard component maintained independently from GeneralUpdate**: once the new version's files are in place and the main app starts, it watches the target process for startup crashes, captures a Dump memory snapshot and a failure-report JSON, and can automatically roll back to the previous version in upgrade mode.

:::warning Bowl is a guard, not an updater
Bowl does **not** download, extract, or replace upgrade packages. Place it at the **last step** of the upgrade flow — start the guard only after file replacement has finished.
:::

## Phase 1: Environment

| Item | Requirement |
| --- | --- |
| .NET SDK | 8.0+ (library targets `netstandard2.0`, compatible with .NET Framework 4.6.1+ / .NET Core 2.0+ / .NET 5+) |
| OS | Windows (fully supported) / Linux (deb/rpm distros); other platforms throw `PlatformNotSupportedException` |
| NuGet | `dotnet add package GeneralUpdate.Bowl` (split into the standalone [GeneralLibrary/Bowl](https://github.com/GeneralLibrary/Bowl) repo since GeneralUpdate 11.0.0; no stable release yet) |

The ProcDump crash-capture tooling is bundled (Windows `procdump.exe` / `procdump64.exe` / `procdump64a.exe`; Linux deb/rpm packages + `install.sh`) — no separate installation needed.

## Phase 2: Minimal integration

Add this where the upgrader has finished replacing files and is about to start the new main app:

```csharp
using GeneralUpdate.Bowl;

var context = new BowlContext
{
    ProcessNameOrId = "MyApp.exe",                       // target process to watch
    DumpFileName = "fail.dmp",                           // Dump output file name
    FailFileName = "fail.json",                          // crash-report JSON file name
    TargetPath = AppDomain.CurrentDomain.BaseDirectory,  // app install root
    FailDirectory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "fail"),
    BackupDirectory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "backup"),
}.Normalize();  // apply defaults: WorkModel=Upgrade, TimeoutMs=30000, DumpType=Full

BowlResult result = await new BowlBootstrap().LaunchAsync(context);
Console.WriteLine($"Success: {result.Success}, Dump captured: {result.DumpCaptured}");
```

## Phase 3: Upgrade-guard mode (recommended for production)

For upgrade scenarios, configure explicitly: on crash, restore the backup directory over the install directory (one-click rollback) and upload the crash report via the `OnCrash` callback.

```csharp
using GeneralUpdate.Bowl;

var version = "2.0.0";
var installPath = AppDomain.CurrentDomain.BaseDirectory;

var context = new BowlContext
{
    ProcessNameOrId = "MyApp.exe",
    DumpFileName = $"{version}_fail.dmp",
    FailFileName = $"{version}_fail.json",
    TargetPath = installPath,
    FailDirectory = Path.Combine(installPath, "fail", version),
    BackupDirectory = Path.Combine(installPath, version),   // pre-upgrade backup
    WorkModel = "Upgrade",        // crash → restore backup + mark UpgradeFail
    ExtendedField = version,
    TimeoutMs = 60_000,           // must exceed the app's normal startup time
    DumpType = DumpType.Mini,     // Mini recommended for production: faster, smaller
    AutoRestore = true,           // roll back automatically on crash
    OnCrash = (info, ct) =>
    {
        Console.WriteLine($"Crash: {info.DumpFilePath}");
        // upload the diagnostics / notify the user / write an audit record here
        return Task.CompletedTask;
    }
};

BowlResult result = await new BowlBootstrap().LaunchAsync(context);

if (result.DumpCaptured && result.Restored)
    Console.WriteLine("The new version crashed; the backup was restored.");
else if (!result.DumpCaptured)
    Console.WriteLine("The new version started normally.");
```

## Phase 4: End-to-end verification

1. **Normal start**: the target process exits without crashing within `TimeoutMs` → `result.DumpCaptured = false`
2. **Simulated crash**: make the target process throw an unhandled exception right after startup → `{version}_fail.dmp` and `{version}_fail.json` appear under `FailDirectory`
3. **Upgrade mode + `AutoRestore = true`**: after a crash, the backup directory overwrites `TargetPath` and `result.Restored = true`

## Notes

| # | Item | Detail |
| --- | --- | --- |
| 1 | Allow enough `TimeoutMs` | Must exceed the app's normal startup time, or monitoring ends too early |
| 2 | Use `DumpType.Mini` in production | Faster and smaller; switch to `Full` for hard-to-diagnose issues |
| 3 | `AutoRestore` requires a valid backup directory | Set `true` explicitly in upgrade mode and ensure `BackupDirectory` exists |
| 4 | `OnCrash` callback exceptions never block recovery | Use the callback only for reporting/notification, not recovery logic |
| 5 | Windows / Linux only | Other platforms throw `PlatformNotSupportedException`; Linux diagnostics export is currently a no-op |

## Next steps

- [Bowl component docs](/en/bowl/doc/Bowl): full API reference, configuration fields, platform differences
- [Bowl execution flow](/en/bowl/doc/Bowl-flow): the complete path from `LaunchAsync` to crash handling
- [Bowl standalone repo](https://github.com/GeneralLibrary/Bowl): source code and issues
- [Bowl samples](https://github.com/GeneralLibrary/GeneralUpdate-Samples/tree/main/src/Bowl)
