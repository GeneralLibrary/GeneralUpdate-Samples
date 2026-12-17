# GeneralUpdate 示例中心

[English](README.md) · [简体中文](README_zh.md) · [GeneralUpdate 主仓库](https://github.com/GeneralLibrary/GeneralUpdate) · [官方文档](https://www.justerzhu.cn/)

一个 Avalonia 桌面应用，包含 **14 个可直接运行的示例**。每页直接调用库的公开 API，并显示步骤时间线、可复制的时间戳日志、百分比和平均速度。

## 快速开始

在有桌面环境的机器上安装 [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)（10.0.201 或兼容的新版本）。首次还原依赖需要访问 NuGet。

```sh
git clone https://github.com/GeneralLibrary/GeneralUpdate-Samples.git
cd GeneralUpdate-Samples
dotnet run
```

应用自动生成素材并启动 Kestrel，监听 `http://127.0.0.1:<动态端口>`，无需另开服务、执行脚本、配置密钥或安装驱动。选择 **标准完整更新 → 运行**，日志中可以看到 v2 的哈希、下载、解压、文件比对，以及同一记录 ID 对应的成功上报（`status=2`）。

**服务端**页面显示实际地址、素材目录和请求流，支持启停和重新生成。停服时需要服务端的示例会禁用运行按钮并提示。由于示例会替换文件、激活插件，可编辑地址只接受当前内嵌服务的回环地址和端口。每次执行使用独立临时目录。Core 的事件总线是进程级的，因此示例串行运行。

顶栏和**设置**页都能切换中英文。设置页提供跟随系统、明色和暗色三种外观。配置保存在系统本地应用数据目录下的 `GeneralUpdate-Samples/settings.json`。

## 示例目录

| 库 | 演示页 | 参考 |
| --- | --- | --- |
| [Core](src/Center/Samples/Core) | 完整更新、断点续传、静默轮询、OSS、SignalR、备份回滚、事件订阅、ZIP 压缩与解压 | [执行流程](https://github.com/GeneralLibrary/GeneralUpdate/blob/master/docs/core-execution-flow.md) |
| [Differential](src/Center/Samples/Differential) | 单文件差分、目录管线、补丁元数据、GUBUNDLE1 容器 | [官方测试](https://github.com/GeneralLibrary/GeneralUpdate/tree/master/tests/DifferentialTest) |
| [Extension](src/Center/Samples/Extension) | 插件生命周期、插件事件订阅 | [扩展系统指南](https://github.com/GeneralLibrary/GeneralUpdate/blob/master/docs/extension-system.md) |

[标准更新示例](src/Center/Samples/Core/StandardUpdateSample.cs) 以 Client 身份调用 `SetSource` 和 `LaunchAsync`。请求的 `?inPlace` 使服务端仅返回 Upgrade 角色的全量包，走 Core 的 **Upgrade-only 原地更新**分支。在 v1 副本中实际应用 v2 并写回 `upgradeClientVersion`，不会退出或替换桌面应用。断点续传会让首次响应在中途断开，可对比开关前后的 `Range: bytes=…` 和 `206`。静默模式立即轮询，暂存完成即解除退出处理，不拉起外部升级程序。

`PatchFormatDetector` 是库内部类型，元数据页通过公开的 `PatchMetadata.Read` 调用它。插件页下载并校验构建时生成的 [HelloPlugin](src/HelloPlugin)，用 `AssemblyContextExtensionLoader` 执行入口，随后从 v1 升到 v2、回滚并卸载。

## 内嵌协议

[SampleServer](src/Server/SampleServer.cs) 是唯一服务端。[DemoAssets](src/Server/DemoAssets.cs) 从 `src/content_client` 和插件编译产物生成两版应用 ZIP、差分补丁、两版插件包和 OSS 清单。请求忽略未知字段，缺失字段采用默认值。

| 方法与路径 | 契约 |
| --- | --- |
| `POST /Upgrade/Verification` | `{version, appType, appKey, platform, productId}` → `{code:200, body:VersionEntry[]}` |
| `POST /Upgrade/Report` | `{recordId, status, type}` → `{code:200, body:true}` |
| `GET /File/Download/{hash}` | 按 SHA256 查找，支持 HTTP Range |
| `GET` 或 `POST /Extension/Query` | `ExtensionQueryDTO` → `HttpResponseDTO<PagedResultDTO<ExtensionDTO>>` |
| `GET /Extension/Download/{id}` | 默认最新插件 ZIP，也可指定 `HelloPlugin@1.0.0` |
| `/UpgradeHub` | SignalR 通过 `ReceiveMessage` 推送序列化的 `PushPayload` |
| `GET /oss/versions.json` | PascalCase 的 `OssVersionRecord[]`，附包大小 |

同时兼容 `/Update/Verification` 与 `/Update/Report`。本机模拟服务不用于生产部署。

## 新增示例只需两步

1. 在 `src/Center/Samples` 新建具有无参构造函数的 [ISample](src/Center/Samples/ISample.cs) 类，声明 `Category`、分类内唯一的短横线式 `Id`、`MinimumLibraryVersion` 和 `RequiresServer`。在 `ExecuteAsync` 直接调用公开 API，使用 `context.Step`、`context.Log`、`context.WorkPath` 和 `context.Token`。可用 `ParameterKey`、`DefaultParameter`、`SwitchKey` 定义表单。类头英文注释注明场景和官方文档路径。
2. 在 [Strings.json](src/Center/Resources/Strings.json) 和 [Strings.zh-Hans.json](src/Center/Resources/Strings.zh-Hans.json) 添加 `<分类小写>.<id>.title`、`.description` 和新步骤、开关的翻译。Lingua、反射导航和测试会自动发现，无需修改 Shell、路由或服务端。

## 构建与升级

```sh
dotnet build
dotnet test src/Tests
dotnet run -p:UseLocalGeneralUpdate=true
```

根项目只负责启动桌面应用，保持 CPM 关闭。所有示例依赖版本集中在 [src/Directory.Packages.props](src/Directory.Packages.props)。公开 NuGet 的 10.5.0 缺少所需加载器和 API，因此默认 `PackageReference` 使用 `src/feed` 随附的 Apache-2.0 **开发快照**，不是公开发布的 11.0 正式版。无需本地主库。快照来自上游提交 [`7c0e133`](https://github.com/GeneralLibrary/GeneralUpdate/commit/7c0e133d0ae47488e272b731e8c5181000552363)，[英文说明](README.md#build-and-upgrade)列出了重打包命令。

本地开发开关默认引用 `D:\GitHub\GeneralUpdate`，可加 `-p:GeneralUpdateRoot=<源码目录>` 覆盖。开发版主库还包含 .NET 11 目标，还原时可能需要 .NET 11 SDK。更新 `GeneralUpdateVersion` 前，先对照 [Protocol.cs](src/Server/Protocol.cs) 比较主库 `VersionEntry`、`OssVersionRecord`、`PushPayload` 和 `ExtensionDTO`，再运行测试。示例最低版本按实际程序集判断，当前快照中的 Differential 为 10.6.0。

快照为上游补充了 [`SilentPollOrchestrator.Completion`](src/feed/silent-completion.patch)。`Stop()` 只停止调度，示例还会等当前轮询和事件分发结束，才允许下一个示例运行。源码模式用 Git 给 `obj` 下的编译副本应用同一补丁，不改动主库源码。上游提供该接口后即可移除补丁和[构建目标](src/feed/SilentCompletion.targets)。

[历史 UI 示例](UI) 和[文档站](website) 独立保留。相关项目：[GeneralUpdate.Tools](https://github.com/GeneralLibrary/GeneralUpdate.Tools) · [GeneralUpdate.Maui](https://github.com/GeneralLibrary/GeneralUpdate.Maui) · [技术支持](https://github.com/GeneralLibrary/GeneralUpdate/issues)。

Copyright 2025 Juster Zhu and contributors. [Apache License 2.0](LICENSE)。
