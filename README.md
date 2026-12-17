# GeneralUpdate Samples

[English](README.md) · [简体中文](README_zh.md) · [GeneralUpdate](https://github.com/GeneralLibrary/GeneralUpdate) · [Documentation](https://www.justerzhu.cn/)

Explore **14 runnable samples** in one Avalonia desktop app. Each page calls the library directly and shows the current step, a copyable timestamped log, progress and throughput.

## Quick start

Use a desktop environment with the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (10.0.201 or a compatible newer SDK). The first restore needs NuGet access.

```sh
git clone https://github.com/GeneralLibrary/GeneralUpdate-Samples.git
cd GeneralUpdate-Samples
dotnet run
```

The app generates the fixtures and starts Kestrel at `http://127.0.0.1:<dynamic port>`. No external server, scripts, keys or driver installation are required. Select **Full update → Run**. The log shows the v2 hash, download, extraction, file comparisons and the success report (`status=2`) for the same record ID.

**Server** shows the actual address, asset directory and request stream. Stop, restart or regenerate there. Server-dependent pages are disabled while offline. Sample addresses are limited to the current local server because the demos replace files and execute a plugin. Each run has its own temporary directory. Runs are serialized because Core uses a process-wide event bus.

Switch English/Chinese in the top bar or **Settings**. System, light and dark themes and language persist in `GeneralUpdate-Samples/settings.json` under the OS local application data folder.

## Samples

| Library | Pages | Reference |
| --- | --- | --- |
| [Core](src/Center/Samples/Core) | Full update, resume, silent polling, OSS, SignalR, backup/restore, events, ZIP round trip | [Execution flow](https://github.com/GeneralLibrary/GeneralUpdate/blob/master/docs/core-execution-flow.md) |
| [Differential](src/Center/Samples/Differential) | Single file, directory pipeline, patch metadata, GUBUNDLE1 | [Upstream tests](https://github.com/GeneralLibrary/GeneralUpdate/tree/master/tests/DifferentialTest) |
| [Extension](src/Center/Samples/Extension) | Plugin lifecycle and event stream | [Extension system](https://github.com/GeneralLibrary/GeneralUpdate/blob/master/docs/extension-system.md) |

The [standard sample](src/Center/Samples/Core/StandardUpdateSample.cs) calls `SetSource` and `LaunchAsync` as a Client. `?inPlace` selects Core's **Upgrade-only** scenario. This applies a real full package to a disposable v1 directory and advances `upgradeClientVersion`, without exiting or replacing the desktop process. Resume deliberately interrupts the first response halfway; compare `Range: bytes=…` / `206` with the full retry when disabled. Silent mode polls immediately and stops once staged, detaching the exit handler instead of launching an updater.

The metadata page calls `PatchMetadata.Read`, the public entry point to the internal `PatchFormatDetector`. The plugin page builds and downloads [HelloPlugin](src/HelloPlugin), verifies its hash, executes its entry point via `AssemblyContextExtensionLoader`, updates v1 to v2, rolls back and uninstalls.

## Embedded protocol

[SampleServer](src/Server/SampleServer.cs) is the only server. [DemoAssets](src/Server/DemoAssets.cs) builds the two application ZIPs, patch, plugin versions and OSS manifest from `src/content_client` and the build output. Unknown JSON properties are ignored; omitted request properties use defaults.

| Method and path | Contract |
| --- | --- |
| `POST /Upgrade/Verification` | `{version, appType, appKey, platform, productId}` → `{code:200, body:VersionEntry[]}` |
| `POST /Upgrade/Report` | `{recordId, status, type}` → `{code:200, body:true}` |
| `GET /File/Download/{hash}` | SHA256 lookup, HTTP Range |
| `GET` or `POST /Extension/Query` | `ExtensionQueryDTO` → `HttpResponseDTO<PagedResultDTO<ExtensionDTO>>` |
| `GET /Extension/Download/{id}` | Latest plugin ZIP, or `HelloPlugin@1.0.0` for the previous release |
| `/UpgradeHub` | SignalR `ReceiveMessage` with a serialized `PushPayload` |
| `GET /oss/versions.json` | PascalCase `OssVersionRecord[]` with byte sizes |

`/Update/Verification` and `/Update/Report` are aliases. This loopback mock is not a production update service.

## Add a sample in two steps

1. Add a parameterless [ISample](src/Center/Samples/ISample.cs) class under `src/Center/Samples`. Set `Category`, a unique kebab-case `Id` within the category, `MinimumLibraryVersion` and `RequiresServer`. Call public APIs directly in `ExecuteAsync`, use `context.Step`, `context.Log`, `context.WorkPath` and `context.Token`. Optional `ParameterKey`, `DefaultParameter` and `SwitchKey` configure the common form. Include the upstream documentation path in an English header comment.
2. Add `<category>.<id>.title`, `.description` and any new step or option keys to both [Strings.json](src/Center/Resources/Strings.json) and [Strings.zh-Hans.json](src/Center/Resources/Strings.zh-Hans.json). Lingua, reflection and the test catalog pick them up automatically. No shell, routing or server edits.

## Build and upgrade

```sh
dotnet build
dotnet test src/Tests
dotnet run -p:UseLocalGeneralUpdate=true
```

The root project launches the desktop and keeps central package management disabled. [src/Directory.Packages.props](src/Directory.Packages.props) owns all sample versions. Default `PackageReference` restore uses `src/feed` for an Apache-2.0 **development snapshot**, not a public 11.0 release: nuget.org 10.5.0 lacks the required loader and APIs. No local GeneralUpdate checkout is needed.

The optional switch uses `D:\GitHub\GeneralUpdate` via `ProjectReference`; override with `-p:GeneralUpdateRoot=<checkout>`. The development tree also targets .NET 11, so its restore may require the .NET 11 SDK. Before changing `GeneralUpdateVersion`, diff `VersionEntry`, `OssVersionRecord`, `PushPayload` and `ExtensionDTO` against [Protocol.cs](src/Server/Protocol.cs), then run the tests. The runtime gate uses the actual assembly version; Differential is 10.6.0 in this snapshot.

The snapshot adds [`SilentPollOrchestrator.Completion`](src/feed/silent-completion.patch) to upstream commit [`7c0e133`](https://github.com/GeneralLibrary/GeneralUpdate/commit/7c0e133d0ae47488e272b731e8c5181000552363). `Stop()` cancels scheduling but does not wait for the current cycle. The demo awaits completion before the shell resets shared listeners. Source mode uses Git to apply the same patch to a build copy under `obj`, not the original source. Remove the patch and [build target](src/feed/SilentCompletion.targets) when upstream provides the API.

To reproduce the feed, run this PowerShell in a disposable checkout of that commit, pointing `$feed` at this repository's absolute `src\feed` path:

```powershell
git apply --ignore-space-change "$feed\silent-completion.patch"
if ($LASTEXITCODE) { throw 'Core patch failed' }
foreach ($lib in 'Differential','Core','Extension','Extension.Loader') {
    $tfm = @()
    if ($lib -in 'Core','Differential') { $tfm += '-p:TargetFrameworks=net10.0' }
    dotnet pack "src\GeneralUpdate.$lib" -c Release -o $feed @tfm `
        -p:PackageVersion=11.0.0-samples.7c0e133.2 -p:IncludeSymbols=false `
        -p:DebugType=portable "-p:PathMap=$($PWD.Path)=/_" -p:EmbedUntrackedSources=false `
        -p:EnableSourceControlManagerQueries=false -p:RepositoryType=git -p:RepositoryBranch=master `
        -p:ContinuousIntegrationBuild=false -p:RepositoryCommit=7c0e133d0ae47488e272b731e8c5181000552363
    if ($LASTEXITCODE) { throw $lib }
}
```

The [legacy UI examples](UI) and [documentation site](website) remain independent. See also [GeneralUpdate.Tools](https://github.com/GeneralLibrary/GeneralUpdate.Tools), [GeneralUpdate.Maui](https://github.com/GeneralLibrary/GeneralUpdate.Maui) and [support](https://github.com/GeneralLibrary/GeneralUpdate/issues).

Copyright 2025 Juster Zhu and contributors. [Apache License 2.0](LICENSE).
