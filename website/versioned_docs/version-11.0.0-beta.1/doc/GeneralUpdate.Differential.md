---
sidebar_position: 6
---

# GeneralUpdate.Differential

**命名空间:** `GeneralUpdate.Differential` | **主要入口:** `GeneralDifferential`（统一工厂）、`DifferentialAlgorithm`、`IBinaryDiffer`、`BsdiffDiffer`、`StreamingHdiffDiffer` | **NuGet 包:** `GeneralUpdate.Differential`

## 1. 组件简介

### 1.1 组件概述

**GeneralUpdate.Differential** 是 GeneralUpdate 的二进制差分组件，专注解决"一个旧文件 + 一个补丁文件 = 一个新文件"的问题。它提供可替换的文件级差分算法（BSDIFF 4.0 / Streaming HDiff）、补丁压缩抽象（BZip2 / Deflate，源码中预留 .NET 6+ Brotli）和 BSDIFF 兼容补丁读写能力。11.0.0 起推荐通过 `GeneralDifferential.Create(DifferentialAlgorithm)` 工厂统一创建算法实例，直接构造 `BsdiffDiffer` / `StreamingHdiffDiffer` 的方式仍然可用。

目录级对比、批量补丁生成、并行调度、删除文件处理和更新流程编排由 `GeneralUpdate.Core` 的 `DiffPipeline` 或 `GeneralUpdate.Tools` 承担。

**核心能力：**

| 能力 | 说明 |
| --- | --- |
| 文件级差分生成 | `CleanAsync(oldFile, newFile, patchFile)` — 对比新旧文件生成 `.patch` 补丁 |
| 文件级差分应用 | `DirtyAsync(oldFile, newFile, patchFile)` — 旧文件 + 补丁 → 新文件 |
| 可替换差分算法 | `BsdiffDiffer`（BSDIFF 4.0，后缀排序）和 `StreamingHdiffDiffer`（块哈希索引） |
| 统一差分工厂 | `GeneralDifferential.Create(DifferentialAlgorithm)` 按枚举创建算法实例（11.0.0 新增）：`Bsdiff`（默认）、`BlockHash`、`StreamingHdiff`（旧名兼容别名） |
| 可替换压缩格式 | BZip2 (0x00)、Deflate (0x01)、Brotli (0x02, net8.0+)、LZMA (0x03, 10.6 新增) |
| BSDIFF 兼容格式 | 10.6 起新补丁写入 33 字节扩展头（格式字节带 0x80 footer 标志）+ 72 字节完整性 footer；旧版 32/33 字节头、无 footer 补丁保持可读 |
| 补丁完整性校验 | footer 携带基础文件与目标文件的 SHA256，应用时逐一验证，损坏补丁明确报 `PatchFormatException` |
| 多文件补丁容器 | `GUBUNDLE1`（10.6 新增）：单文件打包多补丁，含条目上限、路径防护与逐条目校验 |
| 取消支持 | Clean/Dirty 全链路响应 `CancellationToken`（压缩中亦可及时中断） |
| 线程安全 | 内置 differ 和压缩提供器均支持并发调用 |

**解决的业务痛点：**
- 全量更新带宽成本高，差分更新可将更新包从 GB 级降低到 MB 甚至 KB 级
- 不同文件类型和变化模式需要不同的差分策略（细粒度匹配 vs 快速块匹配）
- 压缩算法的选择影响客户端解压速度和补丁体积的平衡

:::note Differential 是底层库，通常不直接使用
大多数场景下你不需要直接调用 `IBinaryDiffer`。目录级差分、批量补丁生成、并行调度和更新流程编排由 `GeneralUpdate.Core` 的 `DiffPipeline` 或 `GeneralUpdate.Tools` 承担。Differential 只解决一个原子问题：**一个旧文件 + 一个补丁文件 = 一个新文件**。
:::

**业务使用场景：**
- 大型桌面应用（多 DLL、资源文件）的增量更新
- 固件/驱动包的二进制差分分发
- 游戏资源热更新
- CI/CD 发布流水线中自动生成增量补丁包

### 1.2 环境与依赖

| 项目 | 说明 |
| --- | --- |
| **版本** | `10.6.0` |
| **目标框架** | `netstandard2.0`; `net8.0`; `net9.0`; `net10.0`; `net11.0`（兼容 .NET Framework 4.6.1+ / .NET Core 2.0+ / .NET 5+；Brotli 格式需 `net8.0`+） |
| **依赖包** | 无外部依赖（纯 .NET BCL；LZMA SDK 已内嵌） |
| **兼容性** | 所有支持 .NET Standard 2.0 的平台 |

---

## 2. 组件功能列表

| 功能名称 | 功能描述 | 类型 | 是否必填 | 备注限制 |
| --- | --- | --- | --- | --- |
| BSDIFF 4.0 差分生成 | 基于后缀排序的经典差分算法，补丁体积稳定 | 基础 | 可选 | `BsdiffDiffer`，默认 BZip2 压缩 |
| BSDIFF 4.0 补丁应用 | 将 BSDIFF 格式补丁应用到旧文件 | 基础 | 可选 | 支持 32/33 字节旧头与 10.6 带完整性 footer 的新格式 |
| Streaming HDiff 差分生成 | 基于 FNV-1a 块哈希索引的快速差分 | 基础 | 可选 | `StreamingHdiffDiffer`，默认 Deflate 压缩 |
| 统一差分工厂 | `GeneralDifferential.Create` 按 `DifferentialAlgorithm` 枚举返回 differ 实例 | 基础 | 可选 | 11.0.0 新增；默认 `Bsdiff`，`BlockHash` 与 `StreamingHdiff` 指同一块哈希算法（后者为旧名兼容） |
| BZip2 压缩 | 补丁控制段/差异段/额外段的 BZip2 压缩 | 基础 | 可选 | 格式字节 `0x00`，`BsdiffDiffer` 默认 |
| Deflate 压缩 | 补丁段的 Deflate 压缩，解压更快 | 基础 | 可选 | 格式字节 `0x01`，`StreamingHdiffDiffer` 默认 |
| LZMA 压缩 | 高压缩比场景的 LZMA 压缩（10.6 新增，内嵌 LZMA SDK） | 基础 | 可选 | 格式字节 `0x03`，仅随完整性 footer 出现 |
| 补丁完整性校验 | footer SHA256 验证基础/目标文件，损坏补丁触发全量回退 | 基础 | 自动 | 10.6 起新补丁默认携带 |
| 多文件补丁容器 | `GUBUNDLE1` 单文件打包多补丁（10.6 新增） | 基础 | 可选 | `BundleReader` / `BundleWriter` |
| 取消支持 | `CleanAsync` / `DirtyAsync` 全链路响应取消令牌 | 基础 | 可选 | 10.6 起压缩中亦可及时中断 |
| 自定义差分算法 | 实现 `IBinaryDiffer` 接入自研算法 | 拓展 | 可选 | 需保证 Clean/Dirty 一致性 |
| 自定义压缩提供器 | 实现 `ICompressionProvider` 替换压缩方式 | 拓展 | 可选 | 自定义格式字节取值 0x04–0x7F（0x80 位保留给 footer 标志） |

---

## 3. API 配置说明

### 3.1 配置字段（属性 Props）

Differential 本身是底层库，不提供配置类。所有参数通过构造函数传入。

**BsdiffDiffer 构造参数：**

| 字段名 | 数据类型 | 默认值 | 是否必填 | 枚举/取值范围 | 说明 |
| --- | --- | --- | --- | --- | --- |
| `compressionProvider` | `ICompressionProvider` | `BZip2CompressionProvider` | 可选 | `BZip2CompressionProvider` / `DeflateCompressionProvider` | 补丁压缩提供器 |

**StreamingHdiffDiffer 构造参数：**

| 字段名 | 数据类型 | 默认值 | 是否必填 | 枚举/取值范围 | 说明 |
| --- | --- | --- | --- | --- | --- |
| `compressionProvider` | `ICompressionProvider` | `DeflateCompressionProvider` | 可选 | `BZip2CompressionProvider` / `DeflateCompressionProvider` | 补丁压缩提供器 |
| `blockSize` | `int` | `65536`（64 KB） | 可选 | 正整数字节数 | 块大小，用于旧文件哈希索引 |
| `maxWindowSize` | `int` | `134217728`（128 MB） | 可选 | 正整数字节数 | 参与计算的最大内存窗口 |

**GeneralDifferential 工厂参数（Create 重载）：**

| 参数 | 数据类型 | 默认值 | 是否必填 | 枚举/取值范围 | 说明 |
| --- | --- | --- | --- | --- | --- |
| `algorithm` | `DifferentialAlgorithm` | `Bsdiff` | 可选 | `Bsdiff` / `BlockHash` / `StreamingHdiff`（旧名兼容） | 差分算法选择，不传时默认 `Bsdiff` |
| `compressionProvider` | `ICompressionProvider` | 按算法各自默认（Bsdiff→BZip2；BlockHash/StreamingHdiff→Deflate） | 可选 | 任意 `ICompressionProvider` 实现 | 补丁压缩提供器；传 `null` 抛 `ArgumentNullException` |
| `blockSize` | `int` | `65536`（64 KB） | 可选 | 正整数字节 | 仅 `BlockHash` / `StreamingHdiff` 有效；对 `Bsdiff` 传入抛 `NotSupportedException` |
| `maxWindowSize` | `int` | `134217728`（128 MB） | 可选 | 正整数字节 | 仅 `BlockHash` / `StreamingHdiff` 有效 |

**DeflateCompressionProvider 构造参数：**

| 字段名 | 数据类型 | 默认值 | 是否必填 | 枚举/取值范围 | 说明 |
| --- | --- | --- | --- | --- | --- |
| `optimalLevel` | `bool` | `true` | 可选 | `true` / `false` | `true` = `CompressionLevel.Optimal`，`false` = `CompressionLevel.Fastest` |

**ICompressionProvider 格式标识：**

| Provider | 格式字节 | 可用性 | 说明 |
| --- | --- | --- | --- |
| `BZip2CompressionProvider` | `0x00` | 完全可用 | BSDIFF 旧补丁兼容，解压成本较高 |
| `DeflateCompressionProvider` | `0x01` | 完全可用 | 解压速度更友好，适合客户端批量应用 |
| `BrotliCompressionProvider` | `0x02` | 仅 .NET 6+ 编译（源码中为完整实现，通过 `#if NET6_0_OR_GREATER` 条件编译） | 当前 `netstandard2.0` 包中不包含，生产不建议使用 |

### 3.2 实例方法

**IBinaryDiffer：**

| 方法名 | 入参明细 | 使用场景 | 注意事项 |
| --- | --- | --- | --- |
| `CleanAsync(string, string, string, CancellationToken)` | `oldFilePath` — 旧文件路径；`newFilePath` — 新文件路径；`patchFilePath` — 补丁输出路径；`cancellationToken` | 发布/构建阶段生成补丁 | 大文件取消不会立即响应，需等待当前文件处理完成 |
| `DirtyAsync(string, string, string, CancellationToken)` | `oldFilePath` — 旧文件路径；`newFilePath` — 补丁还原后文件输出路径；`patchFilePath` — 补丁文件路径；`cancellationToken` | 客户端升级阶段应用补丁 | 不会直接覆盖旧文件，结果写入 `newFilePath` |

### 3.3 回调事件

Differential 不发布事件。进度报告和事件通知由 Core 的 `DiffPipeline` 通过 `DiffProgress` 和 `EventManager` 实现。

---

## 4. 扩展示例（高阶用法）

### 4.1 组件可扩展能力总览

| 扩展接口 | 说明 |
| --- | --- |
| `IBinaryDiffer` | 自定义文件级差分算法，可接入原生库或自研算法 |
| `ICompressionProvider` | 自定义补丁段压缩方式 |

### 4.2 分场景示例

#### 场景 1：自定义差分算法

【场景说明】接入企业内部自研的高压缩率差分算法。

【示例代码】

```csharp
using GeneralUpdate.Differential.Abstractions;

public sealed class HighRatioDiffer : IBinaryDiffer
{
    public Task CleanAsync(
        string oldFilePath,
        string newFilePath,
        string patchFilePath,
        CancellationToken cancellationToken = default)
    {
        // 调用自研算法生成补丁
        // NativeMethods.GeneratePatch(oldFilePath, newFilePath, patchFilePath);
        return Task.CompletedTask;
    }

    public Task DirtyAsync(
        string oldFilePath,
        string newFilePath,
        string patchFilePath,
        CancellationToken cancellationToken = default)
    {
        // 调用自研算法应用补丁
        // NativeMethods.ApplyPatch(oldFilePath, patchFilePath, newFilePath);
        return Task.CompletedTask;
    }
}

// 在 Core DiffPipeline 中使用
using GeneralUpdate.Core.Pipeline;

var pipeline = new DiffPipelineBuilder()
    .UseDiffer(new HighRatioDiffer())
    .WithParallelism(4)
    .Build();

await pipeline.CleanAsync(oldDir, newDir, patchDir);
```

【效果&注意事项】
- 必须保证 `CleanAsync` 产出的补丁能被同一算法的 `DirtyAsync` 正确应用
- 发布侧和客户端必须使用同一套 differ 实现

#### 场景 2：自定义压缩提供器 + BsdiffDiffer

【场景说明】使用 BsdiffDiffer 算法 + Deflate 压缩，获得更快的客户端补丁应用速度。

【示例代码】

```csharp
using GeneralUpdate.Differential.Abstractions;
using GeneralUpdate.Differential.Differ;

// BsdiffDiffer 的精确匹配 + Deflate 的快速解压
var differ = new BsdiffDiffer(
    new DeflateCompressionProvider(optimalLevel: false));

await differ.CleanAsync(oldFile, newFile, patchFile);
await differ.DirtyAsync(oldFile, outputFile, patchFile);
```

【效果&注意事项】
- `optimalLevel: false` 生成更快，适合开发/CI 环境
- `optimalLevel: true` 补丁体积更小，适合生产环境
- 生成和消费两侧都需要能识别 Deflate 格式（`0x01`）

#### 场景 3：StreamingHdiffDiffer 参数调优

【场景说明】大型单文件（200MB+）的差分，调整窗口预算避免内存溢出。

【示例代码】

```csharp
using GeneralUpdate.Differential.Abstractions;
using GeneralUpdate.Differential.Differ;

// 大文件场景：增大窗口，减小块大小以获得更精细匹配
var differ = new StreamingHdiffDiffer(
    compressionProvider: new DeflateCompressionProvider(optimalLevel: true),
    blockSize: 32 * 1024,        // 32 KB 块，更密集的哈希索引
    maxWindowSize: 256 * 1024 * 1024);  // 256 MB，允许读入更大文件

await differ.CleanAsync(oldLargeFile, newLargeFile, patchFile);
```

【效果&注意事项】
- `blockSize` 越小，哈希索引越密集，匹配更精确但内存消耗更大
- `maxWindowSize` 决定加载文件时的内存预算，超出窗口预算的文件自动回退为全内存加载以保证正确性（不会不参与匹配）
- 超大文件建议先在业务侧压测补丁体积和应用还原结果

---

## 5. 常规使用示例

### 5.1 快速入门示例（最简 demo）

```csharp
using GeneralUpdate.Differential;
using GeneralUpdate.Differential.Abstractions;

// 11.0.0 起推荐通过工厂创建；Create() 默认返回 Bsdiff 算法
IBinaryDiffer differ = GeneralDifferential.Create();
// 等价于 GeneralDifferential.Create(DifferentialAlgorithm.Bsdiff)

var oldFile = @"D:\releases\1.0.0\app.dll";
var newFile = @"D:\releases\1.0.1\app.dll";
var patchFile = @"D:\patches\app.dll.patch";
var outputFile = @"D:\restore\app.dll";

// 生成补丁：oldFile + newFile → patchFile
await differ.CleanAsync(oldFile, newFile, patchFile);

// 应用补丁：oldFile + patchFile → outputFile
await differ.DirtyAsync(oldFile, outputFile, patchFile);

// 验证还原结果
var newHash = ComputeSha256(newFile);
var outputHash = ComputeSha256(outputFile);
Console.WriteLine(newHash == outputHash ? "Patch verified." : "MISMATCH!");
```

### 5.2 基础参数组合示例

```csharp
using GeneralUpdate.Differential.Abstractions;
using GeneralUpdate.Differential.Differ;

// 方案 A：经典 BSDIFF + BZip2 → 补丁体积最小
var differA = new BsdiffDiffer();

// 方案 B：经典 BSDIFF + Deflate → 补丁体积小 + 应用更快
var differB = new BsdiffDiffer(new DeflateCompressionProvider(optimalLevel: true));

// 方案 C：工厂创建块哈希算法（BlockHash，即原 StreamingHdiffDiffer）+ Deflate → 生成快 + 应用最快
var differC = GeneralDifferential.Create(
    DifferentialAlgorithm.BlockHash,
    new DeflateCompressionProvider(optimalLevel: true),
    blockSize: 64 * 1024,
    maxWindowSize: 128 * 1024 * 1024);

// 对同一组文件测试三种方案，选择最优
foreach (var differ in new IBinaryDiffer[] { differA, differB, differC })
{
    var sw = Stopwatch.StartNew();
    await differ.CleanAsync(oldFile, newFile, patchFile);
    sw.Stop();

    var patchSize = new FileInfo(patchFile).Length;
    Console.WriteLine($"{differ.GetType().Name}: {sw.ElapsedMilliseconds}ms, {patchSize} bytes");
}
```

### 5.3 真实业务落地示例（通过 Core DiffPipeline 使用）

大多数情况下不直接使用 Differential，而是通过 Core 的 `DiffPipeline` 做目录级差分：

```csharp
using GeneralUpdate.Core;
using GeneralUpdate.Core.Pipeline;
using GeneralUpdate.Core.Models;
using GeneralUpdate.Differential;

// 构建端：对比新旧版本目录，生成补丁
var pipeline = new DiffPipelineBuilder()
    .UseDiffer(GeneralDifferential.Create(DifferentialAlgorithm.BlockHash))
    .WithParallelism(8)         // CI 构建机，高并行度
    .WithStopOnFirstError(true)
    .WithProgress(new Progress<DiffProgress>(p =>
    {
        Console.WriteLine($"[Build] {p.Completed}/{p.Total} {p.CurrentFile}");
    }))
    .Build();

await pipeline.CleanAsync(
    @"D:\builds\v1.0.0",
    @"D:\builds\v1.0.1",
    @"D:\patches\v1.0.0-to-v1.0.1");

// 客户端：通过 GeneralUpdateBootstrap 使用
await new GeneralUpdateBootstrap()
    .SetSource(
        updateUrl: "https://update.mycompany.com/api/upgrade/verification",
        appSecretKey: "prod-key")
    .SetOption(Option.AppType, AppType.Client)
    .SetOption(Option.PatchEnabled, true)
    .SetOption(Option.DiffMode, DiffMode.Parallel)
    .SetOption(Option.MaxConcurrency, 4)
    .UseDiffPipeline(builder => builder
        .UseDiffer(GeneralDifferential.Create(DifferentialAlgorithm.BlockHash))
        .WithParallelism(4))
    .LaunchAsync();
```

---

## 6. 算法选择指南

### Clean 与 Dirty 语义

| 术语 | 方法 | 输入 | 输出 | 常用位置 |
| --- | --- | --- | --- | --- |
| Clean | `CleanAsync` | 旧文件、新文件、补丁输出路径 | `.patch` 补丁文件 | 构建/发布阶段 |
| Dirty | `DirtyAsync` | 旧文件、输出新文件路径、补丁路径 | 还原后的新文件 | 客户端升级阶段 |

### 算法对比

| 对比维度 | `BsdiffDiffer` | `StreamingHdiffDiffer` |
| --- | --- | --- |
| 核心思路 | 经典 BSDIFF 4.0，后缀排序 + 最长匹配 | 块级 FNV-1a 哈希索引 + 字节级扩展匹配 |
| 默认压缩 | BZip2 (0x00) | Deflate (0x01) |
| 补丁应用 | 自实现 BSDIFF Dirty | 委托给 `BsdiffDiffer`（BSDIF 兼容） |
| 补丁体积 | 更稳定，通常更小 | 受文件变化分布影响大，块命中差时可能接近原文件大小 |
| 客户端应用速度 | BZip2 解压较慢 | Deflate 解压更快（约 1.5-5x） |
| 生成内存 | 全量读入新旧文件 | 按 `maxWindowSize` 预算读入 |
| 兼容性 | 兼容旧 BSDIFF/BZip2 补丁 | 适合新项目 |

### 场景推荐

| 场景 | 推荐 |
| --- | --- |
| 补丁体积优先 | `BsdiffDiffer` + BZip2 |
| 客户端应用速度优先 | `StreamingHdiffDiffer`（默认 Deflate） |
| 兼容旧补丁格式 | `BsdiffDiffer`（32 字节旧头自动按 BZip2 处理） |
| 大文件（>500MB） | 先压测，可能需要 `StreamingHdiffDiffer` + 调大 `maxWindowSize` |
| 目录级批量差分 | 通过 Core `DiffPipeline`，配合 `WithParallelism` 提升吞吐 |
| 新项目 | 先用默认配置跑基准，再根据体积和速度需求调整 |

### 并发模型

- 单个 `IBinaryDiffer` 实例线程安全（当 `ICompressionProvider` 线程安全时）
- 真正的多线程差分在 Core `DiffPipeline` 层，通过 `WithParallelism(n)` 控制
- BZip2 / Deflate / LZMA 内置 provider 均支持并发，取消令牌全程贯通

---

## 7. 补丁完整性与容器格式（10.6.0 新增）

### 7.1 补丁完整性 footer

10.6 起由 `CleanAsync` 生成的每个补丁在末尾追加 **72 字节完整性 footer**：

```
┌──────────────────────────────────────────────┐
│ BSDIFF 补丁本体（控制段/差异段/额外段）      │
├──────────────────────────────────────────────┤
│ 头部格式字节 = 0x80 | 压缩格式 ID             │  ← 偏移 32（0x80 = footer 标志位）
├──────────────────────────────────────────────┤
│ "GUPATCH\x01"  （8 字节魔数 + 格式版本）      │  ← footer 起始
│ 基础文件 SHA256（32 字节）                    │
│ 目标文件 SHA256（32 字节）                    │
└──────────────────────────────────────────────┘
```

`DirtyAsync` 应用补丁时：

1. 检测到 footer 标志后读取并验证 footer 结构（魔数不符即判定补丁损坏）；
2. 校验旧文件哈希与 footer 中 `基础文件 SHA256` 一致——**用错基础文件的补丁在应用前即被拒绝**，不再产生损坏的目标文件；
3. 应用补丁后校验输出与 `目标文件 SHA256` 一致，否则删除输出并抛出 `PatchFormatException`。

Core 的 `DiffPipeline` 捕获 `PatchFormatException` 后自动走**全量包回退**，用户侧无需额外处理。

### 7.2 格式兼容矩阵

| 补丁形态 | 头部格式字节 | footer | 10.6+ 读取行为 |
| --- | --- | --- | --- |
| 新补丁（10.6+ 生成） | `0x80 \| format` | ✅ | 校验 footer 后应用；seek 语义为"本元组差异读取前定位" |
| 旧版补丁（≤10.5，BZip2/Deflate） | 裸 `0x00`–`0x02` | ❌ | 兼容读取，seek 语义为"元组末尾定位"（与旧版一致） |
| 旧版补丁但尾部被截断/损坏 | 裸 `0x00`–`0x02` | ❌ | 按旧语义应用（无法检测，与旧版行为一致） |
| 损坏的新补丁 | `0x80 \| format` | 结构不合法 | `PatchFormatException` → 全量回退 |
| 裸 `0x03`（LZMA 无 footer） | `0x03` | ❌ | 拒绝：LZMA 仅随 footer 出现 |

:::note 为什么需要 0x80 标志位
仅凭"尾部是否存在 footer"无法区分"新补丁"与"恰好被截断的旧补丁"，也无法统一新旧两种控制元组的 seek 语义。头部格式字节的 0x80 位把补丁代际显式写进文件，旧版客户端读到不认识的格式字节会明确报错（进而走全量回退），而不是静默错误应用。
:::

### 7.3 GUBUNDLE1 多文件补丁容器

目录级差分会产生"每个变更文件一个 `.patch`"，分发时文件数多、易遗漏。`GUBUNDLE1` 把一批补丁打包为**单个 `.bundle` 文件**：

- 结构：16 字节头（魔数 + 版本 + 条目数）+ 条目表 + 载荷 + 32 字节 footer（SHA256）；条目数上限 100 万
- 写入：`BundleWriter.AddAsync(name, stream)` 逐条添加
- 读取：`BundleReader.Open(path)` 校验表结构、条目范围与路径合法性（拒绝绝对路径与 `..` 穿越）；`OpenEntryStream(name)` 随机访问单条目，`ExtractToDirectoryAsync(dir)` 原子解包并逐条目校验 SHA256
- Core 的 `DiffPipeline` 在补丁以 bundle 下发时自动解包（`MaterializeBundleIfNeeded`），业务侧无感

### 7.4 取消支持

`CleanAsync` / `DirtyAsync` 接受 `CancellationToken`：文件哈希、差异/额外段拷贝、压缩（含 LZMA 压缩执行阶段）与最终校验均在检查点上响应取消，取消后不产出半成品补丁/文件。Core 管线的整体超时因此可以真正中断一个长时间运行的差分步骤。

---

## 相关资源

- [GeneralUpdate 仓库](https://github.com/GeneralLibrary/GeneralUpdate)
- [Samples 差分示例](https://github.com/GeneralLibrary/GeneralUpdate-Samples/tree/main/src/Hub/Samples/DifferentialSample.cs)
- [Core DiffPipeline 文档](GeneralUpdate.Core)
