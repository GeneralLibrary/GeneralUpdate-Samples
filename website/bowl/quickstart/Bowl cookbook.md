---
sidebar_position: 1
title: Bowl 快速入门
---

# Bowl 快速入门

:::tip 🤖 AI Agent 一键集成
复制下面的提示词，粘贴到 AI 编程助手（Cursor、Claude Code、GitHub Copilot 等）的对话框中，即可让它按官方文档把 Bowl 集成到你的项目：

```text
请把 Bowl 崩溃守护组件集成到我的 .NET 桌面项目中（NuGet 包名 GeneralUpdate.Bowl，命名空间 GeneralUpdate.Bowl，类库目标 netstandard2.0；Windows 完整支持，Linux 支持 deb/rpm 发行版）。请严格遵守以下来自官方文档的事实，不要臆造其它 API：

1. Bowl 是启动守护组件，不是更新组件：它在升级后新版本启动阶段监控目标进程是否崩溃，捕获 Dump、生成失败报告，并可自动恢复备份实现回滚。必须放在升级流程的最后一步（文件替换完成之后才启动守护）。
2. 入口写法：var context = new BowlContext { ... }.Normalize(); BowlResult result = await new BowlBootstrap().LaunchAsync(context, CancellationToken.None);（入口类自 10.5.0-rc.1 起由 Bowl 更名为 BowlBootstrap）。
3. BowlContext 必填字段：ProcessNameOrId（被监控进程名或 PID）、DumpFileName（如 "{version}_fail.dmp"）、FailFileName（如 "{version}_fail.json"）、TargetPath（应用安装根目录）、FailDirectory（如 {TargetPath}/fail/{version}）；推荐设置 BackupDirectory（AutoRestore = true 时必须存在）。
4. 关键可选项：WorkModel = "Upgrade"（崩溃后自动恢复备份并标记 UpgradeFail）或 "Normal"（只捕获崩溃不恢复）；DumpType.Full / Mini / Heap（生产环境推荐 Mini）；TimeoutMs（默认 30000，必须大于应用正常启动耗时）；AutoRestore（默认 false，升级模式显式设 true）；ExtendedField（通常存版本号）。
5. 崩溃回调：OnCrash = async (info, ct) => { ... }，CrashInfo 含 DumpFilePath、CrashReportPath、Version、ExitCode；回调异常只记录日志，不会阻断恢复流程。
6. 结果处理：BowlResult 含 Success、DumpCaptured、Restored、DumpFilePath、CrashReportPath、ExitCode。

完成后请输出：完整集成代码（升级守护场景，AutoRestore = true 并带崩溃报告上传回调），并说明 Bowl 在升级流程中的位置。
官方文档：https://www.justerzhu.cn/bowl/quickstart/Bowl%20cookbook
```
:::

这篇手册面向第一次接触 Bowl 的开发者。Bowl（NuGet 包 `GeneralUpdate.Bowl`）是**独立于 GeneralUpdate 维护的启动守护组件**：在新版本文件落地、主程序启动时监控目标进程是否崩溃，崩溃则生成 Dump 内存快照与失败报告 JSON，并可在升级模式下自动回滚到旧版本。

:::warning Bowl 不是更新组件，是守护组件
Bowl **不负责**下载、解压或替换升级包。它应放在升级流程的**最后一步**——文件替换完成后才启动守护。
:::

## Phase 1：环境准备

| 项 | 要求 |
| --- | --- |
| .NET SDK | 8.0+（类库目标 `netstandard2.0`，兼容 .NET Framework 4.6.1+ / .NET Core 2.0+ / .NET 5+） |
| 操作系统 | Windows（完整支持）/ Linux（deb/rpm 发行版）；其他平台抛 `PlatformNotSupportedException` |
| NuGet | `dotnet add package GeneralUpdate.Bowl`（自 GeneralUpdate 11.0.0 起外置至 [GeneralLibrary/Bowl](https://github.com/GeneralLibrary/Bowl) 独立仓库，尚未发布正式版） |

崩溃监控工具 ProcDump 已内置（Windows `procdump.exe` / `procdump64.exe` / `procdump64a.exe`；Linux deb/rpm 包 + `install.sh`），无需单独安装。

## Phase 2：最简集成

在升级程序完成文件替换、即将启动新版主程序的位置加入：

```csharp
using GeneralUpdate.Bowl;

var context = new BowlContext
{
    ProcessNameOrId = "MyApp.exe",                       // 被监控的目标进程
    DumpFileName = "fail.dmp",                           // Dump 输出文件名
    FailFileName = "fail.json",                          // 崩溃报告 JSON 文件名
    TargetPath = AppDomain.CurrentDomain.BaseDirectory,  // 应用安装根目录
    FailDirectory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "fail"),
    BackupDirectory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "backup"),
}.Normalize();  // 应用默认值：WorkModel=Upgrade、TimeoutMs=30000、DumpType=Full

BowlResult result = await new BowlBootstrap().LaunchAsync(context);
Console.WriteLine($"Success: {result.Success}, Dump captured: {result.DumpCaptured}");
```

## Phase 3：升级守护模式（生产推荐）

升级场景推荐显式配置：崩溃后自动把备份目录恢复回安装目录（一键回滚），并通过 `OnCrash` 回调上传崩溃报告。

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
    BackupDirectory = Path.Combine(installPath, version),   // 升级前的备份目录
    WorkModel = "Upgrade",        // 崩溃 → 恢复备份 + 标记 UpgradeFail
    ExtendedField = version,
    TimeoutMs = 60_000,           // 必须大于应用正常启动耗时
    DumpType = DumpType.Mini,     // 生产环境推荐 Mini，更快更小
    AutoRestore = true,           // 崩溃后自动回滚
    OnCrash = (info, ct) =>
    {
        Console.WriteLine($"Crash: {info.DumpFilePath}");
        // 在这里上传诊断包 / 通知用户 / 记录审计
        return Task.CompletedTask;
    }
};

BowlResult result = await new BowlBootstrap().LaunchAsync(context);

if (result.DumpCaptured && result.Restored)
    Console.WriteLine("新版本崩溃，已自动回滚到备份版本。");
else if (!result.DumpCaptured)
    Console.WriteLine("新版本启动正常。");
```

## Phase 4：端到端验证

1. **正常启动**：目标进程在 `TimeoutMs` 内无崩溃退出 → `result.DumpCaptured = false`
2. **模拟崩溃**：让目标进程启动后立即抛出未处理异常 → `FailDirectory` 下生成 `{version}_fail.dmp` 与 `{version}_fail.json`
3. **升级模式 + `AutoRestore = true`**：崩溃后备份目录内容覆盖回 `TargetPath`，`result.Restored = true`

## 注意事项

| # | 事项 | 说明 |
| --- | --- | --- |
| 1 | `TimeoutMs` 要留足 | 必须大于应用正常启动时间，否则监控提前结束 |
| 2 | 生产环境用 `DumpType.Mini` | 更快更小；疑难问题再切换 `Full` |
| 3 | `AutoRestore` 需要备份目录存在 | 升级模式下显式设 `true`，并确保 `BackupDirectory` 有效 |
| 4 | `OnCrash` 回调异常不会阻断恢复 | 回调只做上报/通知，不要放业务恢复逻辑 |
| 5 | 仅支持 Windows / Linux | 其他平台抛 `PlatformNotSupportedException`；Linux 诊断导出当前为 no-op |

## 下一步

- [Bowl 组件文档](/bowl/doc/Bowl)：完整 API 参考、配置字段与平台差异
- [Bowl 执行流程](/bowl/doc/Bowl-flow)：从 `LaunchAsync` 到崩溃处理完成的完整链路
- [Bowl 独立仓库](https://github.com/GeneralLibrary/Bowl)：源码与 issue
- [Bowl 示例代码](https://github.com/GeneralLibrary/GeneralUpdate-Samples/tree/main/src/Bowl)
