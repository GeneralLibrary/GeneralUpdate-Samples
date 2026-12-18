---
sidebar_position: 12
---

# GeneralUpdate-Samples Sample Center

## What this is

GeneralUpdate-Samples is a cross-platform Avalonia desktop application (Windows / Linux) that turns the core capabilities of the GeneralLibrary family into **30 directly runnable sample pages**. It is not a replacement for the documentation — it is documentation you can run. Every page calls the component's public API directly, and you watch it execute: step timeline, live log, progress percentage and throughput are all visible, and the source code behind each page is one click away.

:::info Where to start on your first visit
You do not need to read any component documentation first. Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0), clone the repository, run `dotnet run` — the app generates demo fixtures, starts its embedded server, and follows your operating system language (Chinese / English, switchable any time). Open the first navigation item **Full update**, press **Run**, and follow the timeline: you will see what a complete update does on the network and the file system, step by step.
:::

Repository: [https://github.com/GeneralLibrary/GeneralUpdate-Samples](https://github.com/GeneralLibrary/GeneralUpdate-Samples)

## How it helps you

| Your situation | What the Sample Center does |
| --- | --- |
| You want to integrate GeneralUpdate but don't know where to start | Every sample page is a **runnable, minimal integration**. Open **View code** to read the source, press **Copy**, drop it into your project and adapt it |
| The behavior you observe differs from what you expected | Compare stage by stage against the page's timeline and live log: version check → download → SHA256 → extraction → report. The differing stage is obvious |
| You want to confirm the library's edge-case behavior | Resume with `Range/206`, mirror failover, hash-mismatch rejection, driver update rollback, crash dump capture — dedicated pages reproduce each scenario |
| You hesitate to try risky operations in production | The Drivelution pages rehearse `pnputil`/`dpkg` through a scripted command runner, and Bowl only monitors its bundled test child — **no sample ever modifies your system** |
| You need to build your own update server | The embedded [SampleServer](https://github.com/GeneralLibrary/GeneralUpdate-Samples/tree/main/src/Server) demonstrates the full server contract (verification, reporting, download, SignalR push, OSS manifest); implement against it directly |
| The program to update is not written in .NET (Rust / Go / C++) | The Native group uses the Client + Upgrade processes to replace the exe and dll files it is published as — see [Update programs in other languages with Client + Upgrade](/en/samples/GeneralUpdate.Samples.Native) |

## Quick start

### Run from source (recommended)

```sh
git clone https://github.com/GeneralLibrary/GeneralUpdate-Samples.git
cd GeneralUpdate-Samples
dotnet run
```

The first restore uses the development snapshot packages shipped in `src/feed` (the required 11.0 packages have no public release on nuget.org), so no extra NuGet configuration is needed — but the first restore does require network access.

### What happens on first launch

- The app generates demo fixtures into a temporary directory: two application versions, a patch, plugin packages, driver packages, and an update package for each of the Rust, Go and C++ sample programs
- Kestrel starts the embedded server on a **random port** of `127.0.0.1` and goes online automatically (the top bar shows "Server · Online")
- The UI language follows your operating system; switch Chinese / English in the top bar any time, and pick system / light / dark theme in Settings
- The only persisted configuration is `%LOCALAPPDATA%/GeneralUpdate-Samples/settings.json`

## Reading a sample page

![The GeneralUpdate-Samples Sample Center right after the Full update sample finished: the step timeline on the left, the live log on the right](/img/generalupdate-samples-en.webp)

Every sample page has four areas, and reading them top to bottom is a complete rehearsal:

1. **Header**: component name with its minimum library version, title and a one-line description. **View code** in the top-right opens the page's core source in a dialog; **Copy** at the bottom-right puts it on your clipboard — copying the code into your own project is the recommended way to learn this repository. The pages of the Native group start other processes; the list on the left of the dialog switches to their sources.
2. **Form area**: server address (server-dependent pages only), version parameter, feature switch, scenario picker (such as Drivelution's eight update outcomes). The **Run / Stop** buttons drive the whole sample.
3. **Timeline**: the left panel lists every stage in order with a green dot for completed steps and the current step highlighted; watch the progress bar and average speed to follow the overall flow.
4. **Live log / results**: the right panel shows timestamped log lines by default (one-click copy); pages that produce artifacts (crash reports, backup manifests, batch results) expose a structured results view through the toggle at the top.

:::tip Suggested reading path
Run **Core · Full update** first to understand the main flow; toggle "Verify download checksum" and compare the behavior; then follow your interest — client updates: all Core pages; server integration: SignalR push and OSS manifest; failure recovery: backup/rollback and the Drivelution rollback scenarios. If the program you update is written in Rust, Go or C++, go straight to the **Native** group.
:::

## What the seven groups demonstrate

| Group | Pages | What you learn |
| --- | --- | --- |
| **Core · Updates** | Full update, resume download, silent polling, OSS manifest, SignalR push, backup and rollback, update events | The standard update flow for Client/Upgrade roles; resuming an interrupted transfer; polled silent updates; downloading straight from an OSS manifest; real-time SignalR push; version backup and rollback; event bus subscriptions |
| **Differential · Patches** | Single-file patch, directory pipeline, patch metadata, GUBUNDLE1 container | Generating and applying bsdiff patches; multi-file directory-level pipelines; reading patch metadata for pre-release checks; bundling multiple patches |
| **Extension · Plugins** | Plugin lifecycle, plugin events | The full plugin lifecycle: download → hash verification → activation → upgrade → rollback → uninstall; event interop between host and plugin |
| **Bowl · Crash guard** | Normal monitoring, upgrade with restore, dump size comparison | Wiring crash monitoring to capture dumps and reports; restoring files after a failed upgrade; the size trade-off of Full / Mini / Heap dumps. Degrades with a warning when ProcDump is missing |
| **GeneralZip · Archives** | Round trip, format comparison, encryption, safe browsing, maintenance, special formats | Reading and writing seven formats with benchmarks; AES / SM4 / SM2 encryption; zip-bomb and illegal-path defenses; GBK file names, split archives and other special formats |
| **Drivelution · Drivers** | Inventory, validation, mirror resume, update pipeline, batch update and retention | Driver enumeration and validation gates; download resume through mirrors; eight update outcomes (install / dry run / restart required / upgrade then rollback / already current / device failure rollback / denied retries / timeout); parallel batching and backup retention. Everything is a scripted rehearsal — nothing touches your system |
| **Native · Rust, Go, C++** | Update a Rust program, update a Go program, update a C++ program | The Client + Upgrade processes replace the published files of a program that is not .NET: one exe, or an exe plus a dll. The program starts the updater itself; Core never ends a running program, so a hook in the Upgrade waits for it to exit. [Dedicated page](/en/samples/GeneralUpdate.Samples.Native) |

## Safety boundaries

- The embedded server **listens on the local loopback only**, and a sample page's address field only accepts the current embedded server's loopback address and port — updates are never sent to arbitrary external addresses
- Every run gets its own temporary directory that is cleaned up afterwards; Core's event bus is process-wide, so samples run one at a time by design
- Drivelution's install, rollback and timeout scenarios are answered by a scripted `ICommandRunner`: the `pnputil` / `dpkg` calls are recorded with their arguments and never executed
- Bowl only starts the bundled `Bowl.TestPeer` child; with ProcDump missing it shows a degraded warning instead of failing
- The sample programs (Rust / Go / C++) and the two updater processes the Native pages start all come from a temporary directory, and the update address points at the embedded server only; a finished, stopped or failed run ends them and deletes the directory

## FAQ

- **The Run button is disabled?** That sample needs the server and the server is stopped — start it on the **Server** page. The address field refusing external addresses is a deliberate safety design.
- **Can I run a real driver installation?** Deliberately not. Real installs need administrator rights and signed driver packages; the Drivelution pages rehearse the same code paths with a scripted runner. See the [Drivelution component docs](/en/docs/doc/GeneralUpdate.Drivelution).
- **Bowl says a tool is missing?** Following the [Setup section of the English README](https://github.com/GeneralLibrary/GeneralUpdate-Samples#bowl-crash-guard), place ProcDump into the app's `Applications\Windows` folder and restart — it is detected automatically.
- **Where is the full source of a sample?** **View code** shows the page's core class; the complete projects live under `src/Center/Samples`, organized by library.
- **A Native page says the published files are missing?** The repository ships two versions of each program for three languages under `src/native/published`. If they were removed, run `src/native/build.ps1` or `build.sh` once to build them again.

## See also

- [Update programs in other languages with Client + Upgrade](/en/samples/GeneralUpdate.Samples.Native)
- [GeneralUpdate component docs](/en/docs/doc/Component%20Introduction)
- [GeneralZip docs](/en/zip/doc/GeneralZip)
- [Bowl docs](/en/bowl/doc/Bowl)
- [GeneralUpdate.Tools docs](/en/tools/quickstart/GeneralUpdate.PacketTool)
- [GeneralUpdate repository](https://github.com/GeneralLibrary/GeneralUpdate)
