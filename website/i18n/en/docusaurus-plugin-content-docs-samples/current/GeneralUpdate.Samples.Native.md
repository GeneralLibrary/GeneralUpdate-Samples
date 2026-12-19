---
sidebar_position: 13
---

# Update programs in other languages with Client + Upgrade

## What this is

GeneralUpdate's **Client** and **Upgrade** are two separate processes to begin with: the Client verifies the version and downloads the package, the Upgrade replaces the files, writes the version back and starts the main program again. To them the "main program" is only a file name in the manifest — it does not have to be a .NET application. So they can be used as they are to update the published files of a **Rust, Go or C++** program: one executable, or an executable plus a DLL, exactly as they update the exe and dll files a C# application is published as.

The **Native · Rust, Go, C++** group of the Sample Center has three pages: update a Rust program, update a Go program, update a C++ program. Each one deploys a 1.0.0.0 program, a `generalupdate.manifest.json` and the updater in an `update/` folder into a temporary directory, then lets the **program itself** start the updater and watches it get replaced by 2.0.0.0 and started again.

![The GeneralUpdate-Samples Sample Center after the "Update a Rust program" sample finished: the Native group at the bottom of the navigation on the left, the timeline from deployment to the file comparison in the middle, and the live log of the program, Client, Upgrade and Core on the right](/img/generalupdate-samples-native-en.webp)

The program does not depend on .NET and links against no GeneralUpdate library. Only the two updater processes shipped beside it do.

## What happens in one update

| Stage | Process | What it does |
| --- | --- | --- |
| 1 | Your program (Rust / Go / C++) | Starts `update/Client` at a moment of its choice, does not wait for it and keeps running |
| 2 | Client | Verifies the version against the server from the environment variables → downloads the package → hands it over through Core's encrypted IPC file → starts `update/Upgrade` and exits |
| 3 | Upgrade | Waits for your program to exit → verifies the SHA256 → extracts over the installation directory → writes the new version into the manifest → starts your program again |

The updater runs the very same Core flow a .NET application uses ([execution flow document](https://github.com/GeneralLibrary/GeneralUpdate/blob/master/docs/core-execution-flow.md)). The sample server returns only the main program's package, which is why the log says `Scenario=MainOnly`; Core can update the updater itself in the same run (`UpgradeOnly`, `Both`) — it depends on which packages the server returns.

## What the installation looks like

```text
my-app/                            installation directory (a temporary one in the samples)
├── my-app.exe                     Rust, Go: one file is the whole release
│   my-app-core.dll                C++: an exe plus a dll, both replaced
├── generalupdate.manifest.json
└── update/                        updatePath in the manifest: the updater shipped with the program
    ├── Client.exe                 started by your program
    ├── Upgrade.exe                started by the Client
    ├── GeneralUpdate.Core.dll     the library both processes are built on
    └── …                          the remaining dependencies
```

## One call to integrate

The program only has to start `update/Client`. The three sample languages each use their ordinary way of starting a process:

```rust
// Rust: src/native/rust/src/main.rs
let client = dir.join("update").join(if cfg!(windows) { "Client.exe" } else { "Client" });
std::process::Command::new(client).spawn()?;
```

```go
// Go: src/native/go/main.go
command := exec.Command(filepath.Join(dir, "update", updaterName))
command.Stdout, command.Stderr = os.Stdout, os.Stderr
command.Start()
```

```cpp
// C++: src/native/cpp/main.cpp
CreateProcessW(client.c_str(), nullptr, nullptr, nullptr, TRUE, CREATE_NO_WINDOW, nullptr, nullptr, &startup, &process);
```

The server address reaches the whole process tree through environment variables, which both the Client and the Upgrade read. The Client also accepts `--url`, `--report`, `--key` and `--install` when it is started.

| Variable | Meaning |
| --- | --- |
| `GENERALUPDATE_UPDATEURL` | The verification endpoint, for example `https://host/Upgrade/Verification` |
| `GENERALUPDATE_REPORTURL` | The report endpoint, for example `https://host/Upgrade/Report` |
| `GENERALUPDATE_APPKEY` | The AppKey assigned by the server |

Everything else is in the `generalupdate.manifest.json` beside the program:

```json
{
  "mainAppName": "rust-app.exe",
  "updateAppName": "Upgrade.exe",
  "updatePath": "update",
  "clientVersion": "1.0.0.0",
  "productId": "rust"
}
```

The server returns this program's package according to the `productId` in the request. The package is a zip whose layout is the installation directory's layout — the C++ sample contains `cpp-app.exe` and `cpp-core.dll`.

## Who ends the running program

This is the only difference from a .NET application. A .NET host exits by itself once it has handed the update to the updater, so Core never ends the main program. A native program keeps running, and on Windows its exe and dll are locked while it does, so the Upgrade has to wait for it.

The sample Upgrade registers an `IUpdateHooks` hook (`src/Updater/Upgrade/MainProgramHooks.cs`) that, before a file is replaced:

1. creates `generalupdate.stop` in the installation directory;
2. waits up to five seconds for the program to see the file and exit (the sample programs check every 100 ms);
3. sends a close message to whatever is left and then terminates it;
4. returns `true`, and Core's pipeline continues: verify → extract → write the version back → start the new version.

```csharp
public async Task<bool> OnBeforeUpdateAsync(HookContext ctx)
{
    var program = MainProgram.Locate(ctx.InstallPath);
    var running = MainProgram.Find(program);
    await File.WriteAllTextAsync(Path.Combine(ctx.InstallPath, StopFile), string.Empty);
    // …wait for the exit, then GracefulExit.ShutdownAsync(process, timeout) for the rest…
    return true;
}
```

In your own program, replace "look for `generalupdate.stop`" with the way your program is told to shut down — a named pipe, a signal, a local port. Switch off **The program exits when asked** on the page and the program ignores the file: you then see the fallback, where the process is ended after the grace period and the update is applied all the same.

## What the page shows

- **Timeline**: deploy → inspect the published files → start the program → Client found a newer version → download → Client started Upgrade → Upgrade asks the program to exit → program exited (exit code, cooperative or forced, time taken) → hash verified → extracted → new version applied → Upgrade starts the new version → compare with the release → stop
- **Live log**: the program's own output, the `## client` / `## upgrade` markers and Core's trace from inside both updater processes, in the order they arrive
- **View code**: the sample's orchestration, the program in its language, and the sources of the Client and the Upgrade, switched in the list on the left

![The View code dialog: the list on the left shows the sample, the Rust program's main.rs and the five updater source files; the selected main.rs is displayed on the right](/img/generalupdate-samples-native-code-en.webp)

When the run is over, the sample compares the SHA256 of every installed file with the 2.0.0.0 release, checks the version in the manifest, the output of `--version` and the success report the server received, then stops the new version and deletes the directory.

## Using it in your own project

1. Create two small executables (the sample's [src/Updater](https://github.com/GeneralLibrary/GeneralUpdate-Samples/tree/main/src/Updater) can be adapted directly): the Client calls `GeneralUpdateBootstrap` with `AppType.Client`; the Upgrade uses `AppType.Upgrade` and registers the hook that waits for the main program through `Hooks<T>()`.
2. When you publish, put the build output of both into the program's `update/` folder and write `generalupdate.manifest.json`.
3. Have your program start `update/Client` at a moment of its choice, and give it a way to shut down.
4. Have the server return the package for the `productId`; inside the package, paths are relative to the installation directory.

The target machine needs the .NET runtime for the two updater processes (the samples are framework-dependent and need the .NET 10 runtime; a self-contained publish works too and is larger). **The program being updated does not.**

## Where the sample programs come from

[src/native](https://github.com/GeneralLibrary/GeneralUpdate-Samples/tree/main/src/native) holds the sources in the three languages. [build.ps1](https://github.com/GeneralLibrary/GeneralUpdate-Samples/blob/main/src/native/build.ps1) and [build.sh](https://github.com/GeneralLibrary/GeneralUpdate-Samples/blob/main/src/native/build.sh) compile each program into a 1.0.0.0 and a 2.0.0.0 release on Windows and on Linux, into `src/native/published/<rid>/<language>/<version>/`. The repository already contains the output for `win-x64` and `linux-x64`, so running the samples needs none of these toolchains; they are only needed to rebuild after a source change (cargo, Go and zig as the C++ compiler).

## See also

- [GeneralUpdate-Samples Sample Center](/en/samples/GeneralUpdate.Samples)
- [Core execution flow document](https://github.com/GeneralLibrary/GeneralUpdate/blob/master/docs/core-execution-flow.md)
- [GeneralUpdate component docs](/en/docs/doc/Component%20Introduction)
