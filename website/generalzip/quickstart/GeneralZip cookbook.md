---
sidebar_position: 1
title: GeneralZip 快速入门
---

# GeneralZip 快速入门

:::tip 🤖 AI Agent 一键集成
复制下面的提示词，粘贴到 AI 编程助手（Cursor、Claude Code、GitHub Copilot 等）的对话框中，即可让它按官方文档把 GeneralZip 集成到你的项目：

```text
请把 GeneralZip 压缩组件集成到我的 .NET 项目中（NuGet 包名 GeneralZip，目标框架 netstandard2.0 / net8.0，命名空间 GeneralZip 与 GeneralZip.Abstractions）。请严格遵守以下来自官方文档的事实，不要臆造其它 API：

1. 安装：dotnet add package GeneralZip（核心包零第三方 NuGet 依赖；内置 Rust 原生核心，覆盖 win-x64 / linux-x64 / linux-musl-x64 / linux-arm64 / win-arm64 / win-x86 / osx-x64 / osx-arm64，常规安装无需任何配置）。
2. 最小用法（压缩格式按归档扩展名自动决定，读取时按魔数探测）：
   using GeneralZip;
   // 目录 → 归档
   await GeneralZip.CompressAsync(@"C:\data", @"D:\backup.zip");
   // 归档 → 目录（result.Success / ProcessedCount / FailedCount / Failures）
   var result = await GeneralZip.ExtractAsync(@"D:\backup.zip", @"D:\restore");
   // 探测格式
   Console.WriteLine(GeneralZip.DetectFormat(@"D:\backup.zip")?.Name);
3. 进阶入口：GeneralZipReader（Open / OpenEntryStream / ExtractToDirectory / TestAll）、GeneralZipWriter（CreateNew / AddFile / AddDirectory / AddStream / Finish）、流到流重载、Append / Remove / Convert、同步与 Async 版本；选项用 ArchiveWriteOptions / ArchiveOpenOptions / ExtractionOptions。
4. 支持格式：ZIP、7z、TAR、TAR.GZ、TAR.BZ2、GZ、BZ2、XZ、Zstd、LZ4、Brotli、CPIO 可读写；RAR4/RAR5、ISO9660、CAB 只读。内置加密：ZipCrypto（写入默认关闭）、WinZipAES128、WinZipAES256、SM4-GM、SM2-GM。
5. 注意事项：CompressAsync 源路径不存在会抛 FileNotFoundException；7z/RAR/BZ2/XZ/ZSTD/LZ4/Brotli 需要原生核心（缺失抛 NativeCoreMissingException）；口令应从密钥管理服务获取，不要硬编码；绝对路径与路径穿越条目会被拒绝；WinZip AES-192 不受支持；非 UTF-8 历史压缩包需显式指定 EntryNameEncoding。

完成后请输出：集成所需的每个文件的完整代码（含 using 与异常处理），并说明所选格式与加密方案的理由。
官方文档：https://www.justerzhu.cn/zip/quickstart/GeneralZip%20cookbook
```
:::

这篇手册面向第一次接触 GeneralZip 的开发者。GeneralZip（NuGet 包 `GeneralZip`）是**跨格式、可加密（含国密）、事件驱动**的 .NET 压缩组件：一套统一 API 覆盖十余种归档/压缩格式，按魔数自动探测格式，全程提供事件、`CancellationToken`、并行与流到流操作。它独立于 GeneralUpdate，不感知版本号、更新策略或服务端协议。

## Phase 1：环境准备

| 项 | 要求 |
| --- | --- |
| 目标框架 | `netstandard2.0`（兼容 .NET Framework 4.6.1+ / .NET Core 2.0+ / .NET 5+）/ `net8.0` |
| NuGet | `dotnet add package GeneralZip`（核心包零第三方 NuGet 依赖） |
| 原生核心 | 已内置 Rust 原生库，覆盖 win-x64 / linux-x64 / linux-musl-x64 / linux-arm64 / win-arm64 / win-x86 / osx-x64 / osx-arm64，常规安装无需任何配置 |
| 全局配置 | 不依赖任何全局配置文件 |

## Phase 2：最简集成（压缩 + 解压 + 探测）

```csharp
using GeneralZip;

// 目录 → 归档（格式由扩展名决定）
await GeneralZip.CompressAsync(@"C:\data", @"D:\backup.zip");

// 归档 → 目录
var result = await GeneralZip.ExtractAsync(@"D:\backup.zip", @"D:\restore");
Console.WriteLine($"解压 {result.ProcessedCount} 个条目，失败 {result.FailedCount}，成功：{result.Success}");

// 探测格式（魔数优先，扩展名兜底）
Console.WriteLine(GeneralZip.DetectFormat(@"D:\backup.zip")?.Name);   // "ZIP"
```

## Phase 3：格式与加密速查

**读写矩阵**：

| 能力 | 格式 |
| --- | --- |
| 读 + 写 | ZIP、7z、TAR、TAR.GZ、TAR.BZ2、GZ、BZ2、XZ、Zstd、LZ4、Brotli、CPIO |
| 只读 | RAR4 / RAR5、ISO9660、CAB |

**内置加密算法**：`ZipCrypto`（写入默认关闭，需显式开启）、`WinZipAES128`、`WinZipAES256`、`SM4-GM`、`SM2-GM`（国密）。加密与压缩选项通过 `ArchiveWriteOptions` / `ArchiveOpenOptions` / `ExtractionOptions` 传入，详见[组件文档](/zip/doc/GeneralZip)。

## Phase 4：端到端验证

1. 压缩一个已知目录 → 确认归档文件生成，`DetectFormat` 返回预期格式名
2. 解压到新目录 → `result.Success == true` 且 `ProcessedCount` 与源目录条目数一致
3. 故意解压一个损坏的归档 → `result.Success == false`，失败明细在 `result.Failures`

## 注意事项

| # | 事项 | 说明 |
| --- | --- | --- |
| 1 | 压缩格式由扩展名决定 | `CompressAsync` 按归档扩展名选格式；源路径不存在抛 `FileNotFoundException` |
| 2 | 部分格式依赖原生核心 | 7z / RAR / BZ2 / XZ / ZSTD / LZ4 / Brotli 缺失原生库时抛 `NativeCoreMissingException` |
| 3 | 口令管理 | 口令应从密钥管理服务获取，切勿硬编码 |
| 4 | 路径安全 | 绝对路径与路径穿越条目一律拒绝，记入 `ArchiveResult.Failures` |
| 5 | 兼容性边界 | WinZip AES-192 不受支持；非 UTF-8 历史压缩包需显式指定 `EntryNameEncoding`；7z 不支持追加 |

## 下一步

- [GeneralZip 组件文档](/zip/doc/GeneralZip)：完整 API 参考、加密配置、事件系统与扩展点
- [发布日志](/zip/releaselog/generalzip-releaselog)：版本历史
