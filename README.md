# GeneralUpdate Samples

[English](README.md) · [简体中文](README_zh.md) · [GeneralUpdate](https://github.com/GeneralLibrary/GeneralUpdate) · [Documentation](https://www.justerzhu.cn/)

Explore **30 runnable samples** in one Avalonia desktop app. Each page calls the library directly and shows the current step, a copyable timestamped log, progress and throughput.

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
| [Core](src/Center/Samples/Core) | Full update, resume, silent polling, OSS, SignalR, backup/restore, events | [Execution flow](https://github.com/GeneralLibrary/GeneralUpdate/blob/master/docs/core-execution-flow.md) |
| [Differential](src/Center/Samples/Differential) | Single file, directory pipeline, patch metadata, GUBUNDLE1 | [Upstream tests](https://github.com/GeneralLibrary/GeneralUpdate/tree/master/tests/DifferentialTest) |
| [Extension](src/Center/Samples/Extension) | Plugin lifecycle and event stream | [Extension system](https://github.com/GeneralLibrary/GeneralUpdate/blob/master/docs/extension-system.md) |
| [Bowl](src/Center/Samples/Bowl) | Normal monitoring, Upgrade with restore, dump size comparison | [Bowl](https://github.com/GeneralLibrary/Bowl) |
| [GeneralZip](src/Center/Samples/Zip) | Round trip, format comparison, encryption, safe browsing, maintenance, special formats | [GeneralZip](https://github.com/GeneralLibrary/GeneralZip) |
| [Drivelution](src/Center/Samples/Drivelution) | Driver inventory, package validation, mirror resume, the full update pipeline, batch update and retention | [Drivelution guide](website/docs/doc/GeneralUpdate.Drivelution.md) |
| [Native](src/Center/Samples/Native) | A Rust, a Go and a C++ program updated by the Client/Upgrade processes | [Updater](src/Updater) · [Native programs](src/native) |

The [standard sample](src/Center/Samples/Core/StandardUpdateSample.cs) calls `SetSource` and `LaunchAsync` as a Client. `?inPlace` selects Core's **Upgrade-only** scenario. This applies a real full package to a disposable v1 directory and advances `upgradeClientVersion`, without exiting or replacing the desktop process. Resume deliberately interrupts the first response halfway; compare `Range: bytes=…` / `206` with the full retry when disabled. Silent mode polls immediately and stops once staged, detaching the exit handler instead of launching an updater.

The metadata page calls `PatchMetadata.Read`, the public entry point to the internal `PatchFormatDetector`. The plugin page builds and downloads [HelloPlugin](src/HelloPlugin), verifies its hash, executes its entry point via `AssemblyContextExtensionLoader`, updates v1 to v2, rolls back and uninstalls.

## Bowl crash guard

These three pages work offline. They start only the bundled [Bowl.TestPeer](src/Bowl.TestPeer), adapted from Bowl’s test peer. The child waits for the parent before `--crash-after <seconds>`, `--exit-ok` or `--crash-exitcode <code>`. Windows uses `RaiseFailFastException` because the CLR’s `Environment.FailFast` can terminate without an exception visible to ProcDump `-e`. Only `BowlBootstrap.LaunchAsync` captures dumps, writes reports, exports diagnostics and restores files. A nonzero exit alone need not produce a dump; `BowlResult.ExitCode` belongs to the tool, not the child.

**Setup:** the embedded API in this snapshot uses Microsoft ProcDump, not the standalone supervisor’s createdump or ExitCodeWatcher fallbacks. On Windows install [ProcDump](https://learn.microsoft.com/sysinternals/downloads/procdump) in `Applications\Windows` next to the running app (for example `bin\Debug\net10.0\Applications\Windows\procdump64.exe` on x64). Review the license separately before use. On Linux install [ProcDump for Linux](https://github.com/microsoft/ProcDump-for-Linux) on `PATH`. Neither the binaries nor an installer are distributed here. Missing tools show a warning: Windows fails to launch; on Linux a null strategy preparation returns `false / -1 / false`. A timeout can return the same values and is not evidence of a missing dependency.

**Results:** the switch above the log shows in-memory previews from `fail/{version}`. Windows diagnostics include driver and system text excerpts and EVTX header metadata, subject to OS permissions. Temporary files are removed after each attempt; nothing is uploaded. ProcDump 11.0 supports Full and Mini but rejects Bowl’s Heap flag `-mh`; the comparison keeps the measured sizes and marks the absent file with a dash. This Linux strategy does not distinguish dump types or export Windows diagnostics.

`Normalize()` defaults to Normal. Only Upgrade opts into `AutoRestore=true`; check `restored.txt` for the previous version and the highlighted `OnCrash` callback. Rollback policy normally belongs to Core’s RollbackManager. Bowl’s [host protocol](https://github.com/GeneralLibrary/Bowl/blob/6603ae1d3420e96645d13ef924cc99ec0a1fa6b8/docs/protocol-v1.md) and [diagnostic outbox](https://github.com/GeneralLibrary/Bowl/blob/6603ae1d3420e96645d13ef924cc99ec0a1fa6b8/docs/diagnostic-outbox.md) describe separate reporting mechanisms; these embedded examples do not run either one.

## GeneralZip archives

All six pages work offline and use GeneralZip directly. First entry expands the [upstream fixture](https://github.com/GeneralLibrary/GeneralZip/blob/5ab183727d18a22c588d0743829dedadddee11a0/samples/fixtures/sample.zip) ([MIT](src/Center/Samples/Zip/GeneralZip.LICENSE)) into temporary assets, then adds nested text, binary, GBK and boundary-check fixtures. Leave the source blank for built-in data. The facade forwards overall progress through `options.Progress`; the reader examples also subscribe to `EntryProgress`. Only Test and Extract return `ArchiveResult`. The comparison measures each writable format once on the same 2 MiB file; timings are local, not [published benchmarks](https://github.com/GeneralLibrary/GeneralZip/blob/5ab183727d18a22c588d0743829dedadddee11a0/docs/BENCHMARKS.md).

Try `GeneralZip-Demo-2026` or an incorrect password in the Ursa dialog. AES ZIP, [SM4-GM](https://github.com/GeneralLibrary/GeneralZip/blob/5ab183727d18a22c588d0743829dedadddee11a0/docs/CRYPTO-SPEC.md) and 7z request it through `PasswordRequired`, including at open time for encrypted 7z headers. SM2 uses an ephemeral key pair instead. To preview a highlighted text entry from disk, double-click it or click **Preview**. With the keyboard, press Tab to focus its **Preview** button, then press Enter or Space. The browser checks `TestAll` separately from an expected extraction refusal. Maintenance rewrites the archive, and the four expandable cards cover RAR, Brotli, GBK and split ZIP.

The status strip uses `NativeCoreLoader.TryLoad()` and registry capabilities. ISO, CAB and RAR are read-only. Without `generalzip_native` the five writable formats are ZIP, TAR, TAR.GZ, GZIP and CPIO. AES and SM4 remain available; SM2 **decryption** requires the constant-time native implementation. To verify fallback, rename the native binary in a disposable publish copy under `runtimes/<RID>/native`, unset `GENERALZIP_NATIVE` for that process and restart.

`GeneralZipVersion` defaults to NuGet 1.0.0, matching Core’s dependency. `UseLocalGeneralUpdate=true` also switches to `D:\GitHub\GeneralZip` (override `-p:GeneralZipRoot=<checkout>`). The app resolves the local project instead of loading two versions; the development checkout is 2.0.0. Source mode copies available runtime binaries from that checkout.

## Drivelution drivers

Five pages cover GeneralUpdate.Drivelution on Windows and Linux. **Inventory** reads the platform and enumerates installed drivers — `pnputil /enum-drivers` on Windows, `lsmod` plus `modinfo` on Linux — and is strictly read-only. **Validate** parses the generated package through `GetDriversFromDirectoryAsync` (the INF on Windows, the `.deb` through `dpkg-deb` on Linux), then runs the SHA256, signer trust and OS/architecture gates of `ValidateAsync` and a dry run through the real pipeline; the switch damages the copied package first to show rejection. The placeholder catalog is not signed, so the signer gate rejects the intact package on purpose.

**Download** drives `HttpNetworkDownloader`: the embedded server cuts the primary transfer halfway, the request moves to the mirror and resumes with HTTP `Range` / `206`, and the file is accepted only after its published SHA256 matches. The switch publishes the previous release's hash instead, so the mirror completes the transfer and the file is still rejected and deleted. The server is addressed as `localhost` because the downloader refuses literal loopback IPs.

**Pipeline** runs the genuine platform updater (`WindowsGeneralDrivelution` or `LinuxGeneralDrivelution`) with its real validator, backup, retry and rollback classes, but every `pnputil`/`dpkg` call goes to a scripted `ICommandRunner` that records the exact arguments and answers from an in-memory driver store. Nothing on the machine is installed, exported, deleted or restarted. Scenarios end in different `UpdateStatus` values: fresh install, dry run, restart required (`pnputil` exit 3010 answered through `RestartPromptCallback`), incremental upgrade followed by an explicit `RollbackAsync`, an already-installed skip, a connected device reporting problem code 10 with automatic rollback, an install command denied after retries, and a timeout. The store, export and 3010 scenarios exist on Windows only; Linux rehearses install, dry run, denied (`dpkg -i`, `apt-get -f install`, rollback through `dpkg -r`) and timeout.

**Batch** runs three generated packages through `BatchUpdateAsync`, ordered by `Metadata["Priority"]` regardless of input order or completion order; the switch sets `MaxDegreeOfParallelism = 2`. The lowest-priority package fails (a device problem on Windows, `dpkg -i` exit 1 on Linux) and rolls back while the other two succeed. `ListBackupsAsync`, `BackupManifestStore.Pin` and `PurgeBackupsAsync` then demonstrate retention: a pinned backup survives the purge of everything but the newest.

The driver fixtures are generated, never real drivers: an INF plus placeholder `.cat`/`.sys` bytes on Windows, and the smallest valid `.deb` (an `ar` archive holding `debian-binary`, `control.tar.gz` and `data.tar.gz`) on Linux. The library tracer replaces the process-wide `Trace.Listeners` on its first use; the sample catalog adopts it once at startup, silences its file and console listeners, and relays each run's messages into the page log.

## Programs in other languages

The three **Native** pages update programs that are not .NET applications, with the same two processes a .NET application uses. [Client](src/Updater/Client) verifies against the server, downloads the release and hands it to [Upgrade](src/Updater/Upgrade) through Core's IPC file; Upgrade verifies the hash, extracts the package into the installation directory, writes the version back to the manifest and starts the program again. Both are small C# executables built on Core and ship in the program's `update` folder. The program itself links against nothing and keeps its own toolchain: [Rust](src/native/rust) and [Go](src/native/go) publish one executable each, [C++](src/native/cpp) an executable with a DLL, and the package replaces exactly those files.

The integration is one call in any language: start `update/Client` and do not wait for it. The program passes the server through the `GENERALUPDATE_UPDATEURL`, `GENERALUPDATE_REPORTURL` and `GENERALUPDATE_APPKEY` environment variables (the updater also takes `--url`, `--report`, `--key` and `--install`), and `generalupdate.manifest.json` beside the program names everything else: `mainAppName`, `updateAppName`, `updatePath` and the `productId` the server uses to pick the package.

Core never stops the host it updates — a .NET host exits on its own. A running executable keeps its files locked on Windows, so Upgrade waits first: its `IUpdateHooks.OnBeforeUpdateAsync` creates `generalupdate.stop` in the installation directory, gives the program five seconds to exit, then closes or terminates what is left. The sample programs poll for that file. The switch starts the program with `--ignore-stop` to show the fallback: the process is ended after the grace period and the update is applied all the same.

Each page deploys the 1.0.0.0 files, the manifest and the `Updater` folder — packed by the sample center from its own build output — into a temporary directory, starts the program with `--check-update` and follows the output of the whole chain in the timeline and the live log: the program, the `## client` / `## upgrade` markers and Core's trace. It then compares every installed file with the 2.0.0.0 release by SHA256, checks the manifest and `--version`, waits for the success report and stops the new version.

[src/native/published](src/native/published) ships two versions of each program for `win-x64` and `linux-x64`, so running the samples needs no other toolchain. To rebuild them, run [build.ps1](src/native/build.ps1) on Windows or [build.sh](src/native/build.sh) on Linux with cargo, Go 1.21 or later and zig as the C++ compiler (`pip install ziglang` is enough).

## Embedded protocol

[SampleServer](src/Server/SampleServer.cs) is the only server. [DemoAssets](src/Server/DemoAssets.cs) builds the two application ZIPs, patch, plugin versions, driver packages and OSS manifest from `src/content_client` and the build output, plus one full package per native program from `src/native/published`, selected by `productId`. Unknown JSON properties are ignored; omitted request properties use defaults.

| Method and path | Contract |
| --- | --- |
| `POST /Upgrade/Verification` | `{version, appType, appKey, platform, productId}` → `{code:200, body:VersionEntry[]}` |
| `POST /Upgrade/Report` | `{recordId, status, type}` → `{code:200, body:true}` |
| `GET /File/Download/{hash}/{name?}` | SHA256 lookup, HTTP Range; the optional last segment names the download |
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

The optional switch uses `D:\GitHub\GeneralUpdate` via `ProjectReference`; override with `-p:GeneralUpdateRoot=<checkout>`. The development tree also targets .NET 11, so its restore may require the .NET 11 SDK. Before changing `GeneralUpdateVersion`, diff `VersionEntry`, `OssVersionRecord`, `PushPayload` and `ExtensionDTO` against [Protocol.cs](src/Server/Protocol.cs), then run the tests. The runtime gate uses the actual assembly version; Differential is 10.6.0 and Drivelution is 10.5.0 in this snapshot.

The snapshot adds [`SilentPollOrchestrator.Completion`](src/feed/silent-completion.patch) to upstream commit [`7c0e133`](https://github.com/GeneralLibrary/GeneralUpdate/commit/7c0e133d0ae47488e272b731e8c5181000552363). `Stop()` cancels scheduling but does not wait for the current cycle. The demo awaits completion before the shell resets shared listeners. Source mode uses Git to apply the same patch to a build copy under `obj`, not the original source. Remove the patch and [build target](src/feed/SilentCompletion.targets) when upstream provides the API.

To reproduce the feed, run this PowerShell in a disposable checkout of that commit, pointing `$feed` at this repository's absolute `src\feed` path:

```powershell
git apply --ignore-space-change "$feed\silent-completion.patch"
if ($LASTEXITCODE) { throw 'Core patch failed' }
foreach ($lib in 'Differential','Core','Extension','Extension.Loader','Drivelution') {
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

Bowl has its own `GeneralUpdateBowlVersion` because it is released separately. The same `UseLocalGeneralUpdate` switch selects `D:\GitHub\Bowl` (override `-p:BowlRoot=<checkout>`). To rebuild the Bowl feed snapshot from a clean Bowl checkout, use an empty staging directory and omit all diagnostic binaries and installers. Center normalizes the upstream `export.bat` build copy to Windows line endings for `cmd.exe`.

```powershell
$revision = '6603ae1d3420e96645d13ef924cc99ec0a1fa6b8'
$stage = New-Item -ItemType Directory -Path (Join-Path $env:TEMP ([guid]::NewGuid().ToString()))
git archive --format=tar --output="$stage\bowl.tar" $revision src/GeneralUpdate.Bowl imgs/bowl.jpeg README.md LICENSE
tar -xf "$stage\bowl.tar" -C $stage '--exclude=*.exe' '--exclude=*/Applications/Linux/*'
dotnet pack "$stage\src\GeneralUpdate.Bowl" -c Release -o $feed `
    -p:PackageVersion=10.5.0-rc.2.samples.6603ae1 -p:RepositoryCommit=$revision
```

The [legacy UI examples](UI) and [documentation site](website) remain independent. See also [GeneralUpdate.Tools](https://github.com/GeneralLibrary/GeneralUpdate.Tools), [GeneralUpdate.Maui](https://github.com/GeneralLibrary/GeneralUpdate.Maui) and [support](https://github.com/GeneralLibrary/GeneralUpdate/issues).

Copyright 2025 Juster Zhu and contributors. [Apache License 2.0](LICENSE).
