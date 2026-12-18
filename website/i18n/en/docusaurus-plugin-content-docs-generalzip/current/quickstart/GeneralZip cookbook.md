---
sidebar_position: 1
title: GeneralZip Quickstart
---

# GeneralZip Quickstart

:::tip 🤖 One-click AI agent integration
Copy the prompt below and paste it into your AI coding assistant (Cursor, Claude Code, GitHub Copilot, etc.) to have it integrate GeneralZip into your project following the official docs:

```text
Please integrate the GeneralZip compression component into my .NET project (NuGet package: GeneralZip; target frameworks netstandard2.0 / net8.0; namespaces GeneralZip and GeneralZip.Abstractions). Strictly follow these facts from the official docs — do not invent other APIs:

1. Install: dotnet add package GeneralZip (the core package has zero third-party NuGet dependencies; a Rust native core is bundled for win-x64 / linux-x64 / linux-musl-x64 / linux-arm64 / win-arm64 / win-x86 / osx-x64 / osx-arm64 — regular installs need no setup).
2. Minimal usage (the compression format is inferred from the archive extension; reading detects it via magic bytes):
   using GeneralZip;
   // directory → archive
   await GeneralZip.CompressAsync(@"C:\data", @"D:\backup.zip");
   // archive → directory (result.Success / ProcessedCount / FailedCount / Failures)
   var result = await GeneralZip.ExtractAsync(@"D:\backup.zip", @"D:\restore");
   // detect the format
   Console.WriteLine(GeneralZip.DetectFormat(@"D:\backup.zip")?.Name);
3. Advanced entry points: GeneralZipReader (Open / OpenEntryStream / ExtractToDirectory / TestAll), GeneralZipWriter (CreateNew / AddFile / AddDirectory / AddStream / Finish), stream-to-stream overloads, Append / Remove / Convert, sync and Async variants; options via ArchiveWriteOptions / ArchiveOpenOptions / ExtractionOptions.
4. Supported formats: read/write for ZIP, 7z, TAR, TAR.GZ, TAR.BZ2, GZ, BZ2, XZ, Zstd, LZ4, Brotli, CPIO; read-only for RAR4/RAR5, ISO9660, CAB. Built-in encryption: ZipCrypto (write disabled by default), WinZipAES128, WinZipAES256, SM4-GM, SM2-GM.
5. Caveats: CompressAsync throws FileNotFoundException when the source path does not exist; 7z/RAR/BZ2/XZ/ZSTD/LZ4/Brotli require the native core (missing → NativeCoreMissingException); obtain passwords from a secret manager, never hard-code them; absolute paths and path-traversal entries are rejected; WinZip AES-192 is not supported; non-UTF-8 legacy archives need an explicit EntryNameEncoding.

When done, output: the complete code of every file required for the integration (including usings and error handling), and explain why you chose the archive format and encryption scheme.
Official docs: https://www.justerzhu.cn/en/zip/quickstart/GeneralZip%20cookbook
```
:::

This quickstart is for first-time GeneralZip users. GeneralZip (NuGet package `GeneralZip`) is a **multi-format, encryption-capable (including Chinese national cryptography standards), event-driven** compression component for .NET: one unified API covers a dozen-plus archive/compression formats, formats are auto-detected via magic bytes, and events, `CancellationToken`, parallelism, and stream-to-stream operations are supported throughout. It is independent of GeneralUpdate and knows nothing about version numbers, update strategies, or server protocols.

## Phase 1: Environment

| Item | Requirement |
| --- | --- |
| Target frameworks | `netstandard2.0` (compatible with .NET Framework 4.6.1+ / .NET Core 2.0+ / .NET 5+) / `net8.0` |
| NuGet | `dotnet add package GeneralZip` (the core package has zero third-party NuGet dependencies) |
| Native core | A Rust native library is bundled for win-x64 / linux-x64 / linux-musl-x64 / linux-arm64 / win-arm64 / win-x86 / osx-x64 / osx-arm64 — regular installs need no setup |
| Global config | No global configuration files required |

## Phase 2: Minimal integration (compress + extract + detect)

```csharp
using GeneralZip;

// directory → archive (format inferred from the extension)
await GeneralZip.CompressAsync(@"C:\data", @"D:\backup.zip");

// archive → directory
var result = await GeneralZip.ExtractAsync(@"D:\backup.zip", @"D:\restore");
Console.WriteLine($"Extracted {result.ProcessedCount} entries, {result.FailedCount} failed, success: {result.Success}");

// detect the format (magic bytes first, extension as fallback)
Console.WriteLine(GeneralZip.DetectFormat(@"D:\backup.zip")?.Name);   // "ZIP"
```

## Phase 3: Format and encryption quick reference

**Read/write matrix**:

| Capability | Formats |
| --- | --- |
| Read + write | ZIP, 7z, TAR, TAR.GZ, TAR.BZ2, GZ, BZ2, XZ, Zstd, LZ4, Brotli, CPIO |
| Read-only | RAR4 / RAR5, ISO9660, CAB |

**Built-in encryption**: `ZipCrypto` (write disabled by default, enable explicitly), `WinZipAES128`, `WinZipAES256`, `SM4-GM`, `SM2-GM` (Chinese national cryptography standards). Encryption and compression options are passed via `ArchiveWriteOptions` / `ArchiveOpenOptions` / `ExtractionOptions` — see the [component docs](/en/zip/doc/GeneralZip) for details.

## Phase 4: End-to-end verification

1. Compress a known directory → the archive is created and `DetectFormat` returns the expected format name
2. Extract into a fresh directory → `result.Success == true` and `ProcessedCount` matches the source entry count
3. Deliberately extract a corrupted archive → `result.Success == false` with details in `result.Failures`

## Notes

| # | Item | Detail |
| --- | --- | --- |
| 1 | Compression format follows the extension | `CompressAsync` picks the format from the archive extension; a missing source path throws `FileNotFoundException` |
| 2 | Some formats need the native core | 7z / RAR / BZ2 / XZ / ZSTD / LZ4 / Brotli throw `NativeCoreMissingException` when the native library is missing |
| 3 | Password handling | Obtain passwords from a secret manager, never hard-code them |
| 4 | Path safety | Absolute paths and path-traversal entries are always rejected and recorded in `ArchiveResult.Failures` |
| 5 | Compatibility boundaries | WinZip AES-192 is not supported; non-UTF-8 legacy archives need an explicit `EntryNameEncoding`; 7z does not support append |

## Next steps

- [GeneralZip component docs](/en/zip/doc/GeneralZip): full API reference, encryption configuration, event system and extension points
- [Release log](/en/zip/releaselog/generalzip-releaselog): version history
