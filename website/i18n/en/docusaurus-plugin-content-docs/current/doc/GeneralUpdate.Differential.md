---
sidebar_position: 6
---

# GeneralUpdate.Differential

**Namespace:** `GeneralUpdate.Differential` | **Main Entry Points:** `GeneralDifferential` (unified factory), `DifferentialAlgorithm`, `IBinaryDiffer`, `BsdiffDiffer`, `StreamingHdiffDiffer` | **NuGet Package:** `GeneralUpdate.Differential`

## 1. Component Overview

### 1.1 Introduction

**GeneralUpdate.Differential** is the binary differential component of GeneralUpdate, focused on solving "one old file + one patch file = one new file". It provides pluggable file-level diff algorithms (BSDIFF 4.0 / Streaming HDiff), patch compression abstractions (BZip2 / Deflate / Brotli reserved), and BSDIFF-compatible patch read/write capabilities. Since 11.0.0 the recommended way to create algorithm instances is the `GeneralDifferential.Create(DifferentialAlgorithm)` factory; direct construction of `BsdiffDiffer` / `StreamingHdiffDiffer` remains supported.

Directory-level comparison, batch patch generation, parallel scheduling, deleted file handling, and update workflow orchestration are handled by `GeneralUpdate.Core`'s `DiffPipeline` or `GeneralUpdate.Tools`.

**Core Capabilities:**

| Capability | Description |
| --- | --- |
| File-Level Diff Generation | `CleanAsync(oldFile, newFile, patchFile)` — compare old & new files to generate `.patch` |
| File-Level Diff Application | `DirtyAsync(oldFile, newFile, patchFile)` — old file + patch → new file |
| Pluggable Diff Algorithms | `BsdiffDiffer` (BSDIFF 4.0, suffix sort) and `StreamingHdiffDiffer` (block hash indexing) |
| Unified Diff Factory | `GeneralDifferential.Create(DifferentialAlgorithm)` creates algorithm instances by enum (new in 11.0.0): `Bsdiff` (default), `BlockHash`, `StreamingHdiff` (legacy alias) |
| Pluggable Compression | BZip2 (0x00), Deflate (0x01), Brotli (0x02, .NET 8+), LZMA (0x03, new in 10.6) |
| BSDIFF Compatible Format | patches produced since 10.6 carry a 33-byte extended header (format byte with the 0x80 footer flag) + a 72-byte integrity footer; legacy 32/33-byte headers and footer-less patches stay readable |
| Patch Integrity Verification | the footer carries SHA256 of the base and target files, verified on application; corrupted patches raise `PatchFormatException` |
| Multi-File Patch Container | `GUBUNDLE1` (new in 10.6): many patches packed into one file, with entry caps, path protection and per-entry verification |
| Cancellation | Clean/Dirty honor a `CancellationToken` across the pipeline (including mid-compression) |
| Thread Safety | Built-in differ and compression providers support concurrent calls |

**Business Problems Solved:**
- Full updates have high bandwidth costs; differential updates can reduce packages from GB to MB or KB
- Different file types and change patterns need different diff strategies
- Compression algorithm choice affects client decompression speed vs patch size trade-off

**Use Cases:**
- Incremental updates for large desktop apps (multiple DLLs, resource files)
- Binary differential distribution for firmware/driver packages
- Game resource hot updates
- Automated incremental patch generation in CI/CD pipelines

### 1.2 Environment & Dependencies

| Item | Description |
| --- | --- |
| **Version** | `10.6.0` |
| **Target Framework** | `netstandard2.0`; `net8.0`; `net9.0`; `net10.0`; `net11.0` (.NET Framework 4.6.1+ / .NET Core 2.0+ / .NET 5+; the Brotli format requires `net8.0`+) |
| **Dependencies** | None (pure .NET BCL; the LZMA SDK is vendored) |
| **Compatibility** | All .NET Standard 2.0 platforms |

---

## 2. Feature List

| Feature | Description | Type | Required | Notes |
| --- | --- | --- | --- | --- |
| BSDIFF 4.0 Diff Generation | Classic suffix-sort diff algorithm with stable patch sizes | Core | Optional | `BsdiffDiffer`, default BZip2 |
| BSDIFF 4.0 Patch Application | Apply BSDIFF format patches to old files | Core | Optional | Supports both 32/33 byte headers |
| Streaming HDiff Generation | FNV-1a block hash-based fast diff | Core | Optional | `StreamingHdiffDiffer`, default Deflate |
| Unified Diff Factory | `GeneralDifferential.Create` returns a differ instance for a `DifferentialAlgorithm` value | Core | Optional | New in 11.0.0; defaults to `Bsdiff`; `BlockHash` and `StreamingHdiff` both name the block-hash algorithm (the latter is the legacy alias) |
| BZip2 Compression | BZip2 compression for patch segments | Core | Optional | Format byte `0x00`, `BsdiffDiffer` default |
| Deflate Compression | Deflate compression for patch segments, faster decompression | Core | Optional | Format byte `0x01`, `StreamingHdiffDiffer` default |
| LZMA Compression | High-ratio LZMA compression (new in 10.6, vendored LZMA SDK) | Core | Optional | Format byte `0x03`, always paired with the integrity footer |
| Patch Integrity Verification | footer SHA256 verifies the base/target files; corrupted patches trigger the full-package fallback | Core | Automatic | New patches carry it by default since 10.6 |
| Multi-File Patch Container | `GUBUNDLE1` packs many patches into one file (new in 10.6) | Core | Optional | `BundleReader` / `BundleWriter` |
| Cancellation | `CleanAsync` / `DirtyAsync` honor a cancellation token end to end | Core | Optional | Compression can be interrupted promptly since 10.6 |
| Custom Diff Algorithm | Implement `IBinaryDiffer` for proprietary algorithms | Extended | Optional | Must ensure Clean/Dirty consistency |
| Custom Compression Provider | Implement `ICompressionProvider` to swap compression | Extended | Optional | Custom format bytes use 0x04-0x7F (bit 0x80 is reserved for the footer flag) |

---

## 3. API Configuration Reference

### 3.1 Configuration Properties (Props)

Differential is a low-level library with no configuration classes. All parameters are passed via constructors.

**BsdiffDiffer Constructor Parameters:**

| Parameter | Type | Default | Required | Values | Description |
| --- | --- | --- | --- | --- | --- |
| `compressionProvider` | `ICompressionProvider` | `BZip2CompressionProvider` | Optional | `BZip2CompressionProvider` / `DeflateCompressionProvider` | Patch compression provider |

**StreamingHdiffDiffer Constructor Parameters:**

| Parameter | Type | Default | Required | Values | Description |
| --- | --- | --- | --- | --- | --- |
| `compressionProvider` | `ICompressionProvider` | `DeflateCompressionProvider` | Optional | `BZip2CompressionProvider` / `DeflateCompressionProvider` | Patch compression provider |
| `blockSize` | `int` | `65536` (64 KB) | Optional | Positive integer bytes | Block size for old file hash indexing |
| `maxWindowSize` | `int` | `134217728` (128 MB) | Optional | Positive integer bytes | Max memory window for computation |

**GeneralDifferential Factory Parameters (Create overloads):**

| Parameter | Type | Default | Required | Values | Description |
| --- | --- | --- | --- | --- | --- |
| `algorithm` | `DifferentialAlgorithm` | `Bsdiff` | Optional | `Bsdiff` / `BlockHash` / `StreamingHdiff` (legacy alias) | Diff algorithm selection; defaults to `Bsdiff` when omitted |
| `compressionProvider` | `ICompressionProvider` | Per-algorithm default (Bsdiff→BZip2; BlockHash/StreamingHdiff→Deflate) | Optional | Any `ICompressionProvider` implementation | Patch compression provider; `null` throws `ArgumentNullException` |
| `blockSize` | `int` | `65536` (64 KB) | Optional | Positive integer bytes | Block-hash algorithms only; throws `NotSupportedException` when given with `Bsdiff` |
| `maxWindowSize` | `int` | `134217728` (128 MB) | Optional | Positive integer bytes | Block-hash algorithms only |

**ICompressionProvider Format Identifiers:**

| Provider | Format Byte | Availability | Description |
| --- | --- | --- | --- |
| `BZip2CompressionProvider` | `0x00` | Fully available | Legacy BSDIFF compatible, higher decompression cost |
| `DeflateCompressionProvider` | `0x01` | Fully available | Faster decompression, better for client batch apply |
| `BrotliCompressionProvider` | `0x02` | .NET 6+ only (full implementation in source behind `#if NET6_0_OR_GREATER` conditional compilation) | Not included in current `netstandard2.0` package; not recommended for production |

### 3.2 Instance Methods

**IBinaryDiffer:**

| Method | Parameters | Returns | Use Case | Notes |
| --- | --- | --- | --- | --- |
| `CleanAsync(string, string, string, CancellationToken)` | `oldFilePath`, `newFilePath`, `patchFilePath`, `cancellationToken` | `Task` | Generate patch during build/release | Large file cancellation not immediate |
| `DirtyAsync(string, string, string, CancellationToken)` | `oldFilePath`, `newFilePath` (restored output), `patchFilePath`, `cancellationToken` | `Task` | Apply patch during client upgrade | Result written to `newFilePath`, not overwriting old file |

### 3.3 Callback Events

Differential does not publish events. Progress reporting and event notifications are implemented by Core's `DiffPipeline` via `DiffProgress` and `EventManager`.

---

## 4. Advanced Examples

### 4.1 Extension Points Overview

| Extension Interface | Description |
| --- | --- |
| `IBinaryDiffer` | Custom file-level diff algorithm; can integrate native libraries or proprietary algorithms |
| `ICompressionProvider` | Custom patch segment compression |

### 4.2 Examples by Scenario

#### Scenario 1: Custom Diff Algorithm

**Description:** Integrate an in-house high-compression-ratio diff algorithm.

```csharp
using GeneralUpdate.Differential.Abstractions;

public sealed class HighRatioDiffer : IBinaryDiffer
{
    public Task CleanAsync(
        string oldFilePath, string newFilePath, string patchFilePath,
        CancellationToken cancellationToken = default)
    {
        // Call proprietary algorithm to generate patch
        return Task.CompletedTask;
    }

    public Task DirtyAsync(
        string oldFilePath, string newFilePath, string patchFilePath,
        CancellationToken cancellationToken = default)
    {
        // Call proprietary algorithm to apply patch
        return Task.CompletedTask;
    }
}

// Use in Core DiffPipeline
var pipeline = new DiffPipelineBuilder()
    .UseDiffer(new HighRatioDiffer())
    .WithParallelism(4)
    .Build();
```

#### Scenario 2: Custom Compression Provider + BsdiffDiffer

**Description:** Use BsdiffDiffer's precise matching with Deflate's fast decompression for better client-side patch application speed.

```csharp
using GeneralUpdate.Differential.Abstractions;
using GeneralUpdate.Differential.Differ;

var differ = new BsdiffDiffer(
    new DeflateCompressionProvider(optimalLevel: false));

await differ.CleanAsync(oldFile, newFile, patchFile);
await differ.DirtyAsync(oldFile, outputFile, patchFile);
```

#### Scenario 3: StreamingHdiffDiffer Parameter Tuning

**Description:** Large single files (200MB+) need adjusted window budget to avoid OOM.

```csharp
var differ = new StreamingHdiffDiffer(
    compressionProvider: new DeflateCompressionProvider(optimalLevel: true),
    blockSize: 32 * 1024,           // 32 KB blocks for denser hash indexing
    maxWindowSize: 256 * 1024 * 1024);  // 256 MB for large files

await differ.CleanAsync(oldLargeFile, newLargeFile, patchFile);
```

---

## 5. Basic Usage Examples

### 5.1 Quick Start (Minimal Demo)

```csharp
using GeneralUpdate.Differential;
using GeneralUpdate.Differential.Abstractions;

// Prefer the factory (new in 11.0.0); Create() defaults to the Bsdiff algorithm
IBinaryDiffer differ = GeneralDifferential.Create();
// Equivalent to GeneralDifferential.Create(DifferentialAlgorithm.Bsdiff)

var oldFile = @"D:\releases\1.0.0\app.dll";
var newFile = @"D:\releases\1.0.1\app.dll";
var patchFile = @"D:\patches\app.dll.patch";
var outputFile = @"D:\restore\app.dll";

// Generate patch: oldFile + newFile → patchFile
await differ.CleanAsync(oldFile, newFile, patchFile);

// Apply patch: oldFile + patchFile → outputFile
await differ.DirtyAsync(oldFile, outputFile, patchFile);
```

### 5.2 Basic Parameter Combination

```csharp
// Option A: Classic BSDIFF + BZip2 → smallest patch size
var differA = new BsdiffDiffer();

// Option B: Classic BSDIFF + Deflate → small patch + faster apply
var differB = new BsdiffDiffer(new DeflateCompressionProvider(optimalLevel: true));

// Option C: factory-created BlockHash (formerly StreamingHdiffDiffer) + Deflate → fast generation + fastest apply
var differC = GeneralDifferential.Create(
    DifferentialAlgorithm.BlockHash,
    new DeflateCompressionProvider(optimalLevel: true),
    blockSize: 64 * 1024,
    maxWindowSize: 128 * 1024 * 1024);
```

### 5.3 Production Usage (via Core DiffPipeline)

Most scenarios use Differential indirectly through Core's `DiffPipeline`:

```csharp
using GeneralUpdate.Core;
using GeneralUpdate.Core.Pipeline;
using GeneralUpdate.Core.Models;
using GeneralUpdate.Differential;

// Build side: compare old/new version directories, generate patches
var pipeline = new DiffPipelineBuilder()
    .UseDiffer(GeneralDifferential.Create(DifferentialAlgorithm.BlockHash))
    .WithParallelism(8)
    .WithProgress(new Progress<DiffProgress>(p =>
        Console.WriteLine($"[Build] {p.Completed}/{p.Total} {p.CurrentFile}")))
    .Build();

await pipeline.CleanAsync(@"D:\builds\v1.0.0", @"D:\builds\v1.0.1", @"D:\patches\v1.0.0-to-v1.0.1");

// Client side: via GeneralUpdateBootstrap
await new GeneralUpdateBootstrap()
    .SetSource(updateUrl: "https://update.mycompany.com/api/upgrade/verification", appSecretKey: "prod-key")
    .SetOption(Option.AppType, AppType.Client)
    .SetOption(Option.PatchEnabled, true)
    .UseDiffPipeline(builder => builder
        .UseDiffer(GeneralDifferential.Create(DifferentialAlgorithm.BlockHash))
        .WithParallelism(4))
    .LaunchAsync();
```

---

## 6. Algorithm Selection Guide

### Clean vs Dirty Semantics

| Term | Method | Input | Output | Typical Location |
| --- | --- | --- | --- | --- |
| Clean | `CleanAsync` | Old file, new file, patch output path | `.patch` file | Build/release phase |
| Dirty | `DirtyAsync` | Old file, output new file path, patch path | Restored new file | Client upgrade phase |

### Algorithm Comparison

| Dimension | `BsdiffDiffer` | `StreamingHdiffDiffer` |
| --- | --- | --- |
| Core Approach | Classic BSDIFF 4.0, suffix sort + longest match | FNV-1a block hash indexing + byte-level extension |
| Default Compression | BZip2 (0x00) | Deflate (0x01) |
| Patch Application | Self-implemented BSDIFF Dirty | Delegates to `BsdiffDiffer` (BSDIFF compatible) |
| Patch Size | More stable, typically smaller | Sensitive to change distribution |
| Client Apply Speed | BZip2 decompression slower | Deflate decompression faster (~1.5-5x) |
| Generation Memory | Full read of old & new files | Budgeted by `maxWindowSize` |
| Compatibility | Compatible with legacy BSDIFF/BZip2 patches | Better for new projects |

### Recommendations by Scenario

| Scenario | Recommendation |
| --- | --- |
| Patch size priority | `BsdiffDiffer` + BZip2 |
| Client apply speed priority | `StreamingHdiffDiffer` (default Deflate) |
| Legacy patch format compatibility | `BsdiffDiffer` (32-byte legacy header auto-treated as BZip2) |
| Large files (>500MB) | Benchmark first; may need `StreamingHdiffDiffer` + larger `maxWindowSize` |
| Directory-level batch diff | Via Core `DiffPipeline` with `WithParallelism` |
| New project | Run baseline with defaults, adjust based on size/speed needs |

---

### Concurrency Model

- A single `IBinaryDiffer` instance is thread-safe (provided the `ICompressionProvider` is thread-safe)
- True multi-threaded diffing lives in the Core `DiffPipeline` layer, controlled via `WithParallelism(n)`
- The built-in BZip2 / Deflate / LZMA providers all support concurrency, with cancellation tokens flowing through end to end

---

## 7. Patch integrity & container formats (10.6.0 new)

### 7.1 Patch integrity footer

Since 10.6 every patch produced by `CleanAsync` ends with a **72-byte integrity footer**:

```
+--------------------------------------------------------------+
| BSDIFF patch body (control / diff / extra segments)          |
+--------------------------------------------------------------+
| header format byte = 0x80 | compression format ID            |  <- offset 32 (0x80 = footer flag)
+--------------------------------------------------------------+
| "GUPATCH\x01"  (8-byte magic + format version)               |  <- footer start
| base file SHA256 (32 bytes)                                   |
| target file SHA256 (32 bytes)                                 |
+--------------------------------------------------------------+
```

When `DirtyAsync` applies a patch:

1. On seeing the footer flag it reads and validates the footer structure (a wrong magic means the patch is corrupt);
2. The old file's hash is verified against the footer's `base file SHA256` — **a patch applied to the wrong base file is rejected before application** instead of producing a damaged target;
3. After application the output is verified against the `target file SHA256`; on mismatch the output is deleted and a `PatchFormatException` is raised.

Core's `DiffPipeline` catches `PatchFormatException` and automatically falls back to the full package — no extra handling is required on your side.

### 7.2 Format compatibility matrix

| Patch shape | Header format byte | Footer | Reader behavior (10.6+) |
| --- | --- | --- | --- |
| New patch (10.6+) | `0x80 \| format` | yes | verify the footer, then apply; seek semantics are "seek before this tuple's diff read" |
| Legacy patch (10.5 or older, BZip2/Deflate) | bare `0x00`-`0x02` | no | read compatibly; seek semantics stay "at the end of the tuple" (identical to legacy) |
| Legacy patch with a truncated/damaged tail | bare `0x00`-`0x02` | no | applied with legacy semantics (undetectable, same as legacy) |
| Damaged new patch | `0x80 \| format` | invalid structure | `PatchFormatException` -> full-package fallback |
| Bare `0x03` (LZMA without footer) | `0x03` | no | rejected: LZMA only appears with a footer |

:::note Why the 0x80 flag
The mere presence of a trailing footer cannot distinguish a "new patch" from a "legacy patch that happened to be truncated", nor unify the two generations of control-tuple seek semantics. The 0x80 bit of the header format byte writes the patch generation explicitly into the file: an old client reading an unknown format byte fails loudly (and falls back to the full package) instead of silently mis-applying.
:::

### 7.3 GUBUNDLE1 multi-file patch container

Directory-level diffing produces one `.patch` per changed file — many files to ship and easy to miss. `GUBUNDLE1` packs a batch of patches into a **single `.bundle` file**:

- Layout: a 16-byte header (magic + version + entry count) + an entry table + the payload + a 32-byte footer (SHA256); the entry count is capped at one million
- Writing: `BundleWriter.AddAsync(name, stream)` adds entries one by one
- Reading: `BundleReader.Open(path)` validates the table structure, entry ranges and path safety (absolute paths and `..` traversal are rejected); `OpenEntryStream(name)` gives random access to one entry, `ExtractToDirectoryAsync(dir)` extracts atomically with per-entry SHA256 verification
- Core's `DiffPipeline` unpacks bundles automatically (`MaterializeBundleIfNeeded`) — transparent to callers

### 7.4 Cancellation support

`CleanAsync` / `DirtyAsync` accept a `CancellationToken`: file hashing, the diff/extra segment copies, compression (including the LZMA compression execution) and the final verification all respond at checkpoints; a cancelled run produces no half-written patch or file. The Core pipeline's overall timeout can therefore genuinely interrupt a long-running diff step.

---

## Related Resources

- [GeneralUpdate Repository](https://github.com/GeneralLibrary/GeneralUpdate)
- [Differential Sample](https://github.com/GeneralLibrary/GeneralUpdate-Samples/tree/main/src/Hub/Samples/DifferentialSample.cs)
- [Core DiffPipeline Docs](GeneralUpdate.Core)