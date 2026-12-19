# GeneralUpdate 示例中心

[English](README.md) · [简体中文](README_zh.md) · [GeneralUpdate 主仓库](https://github.com/GeneralLibrary/GeneralUpdate) · [官方文档](https://www.justerzhu.cn/)

一个 Avalonia 桌面应用，包含 **30 个可直接运行的示例**。每页直接调用库的公开 API，并显示步骤时间线、可复制的时间戳日志、百分比和平均速度。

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
| [Core](src/Center/Samples/Core) | 完整更新、断点续传、静默轮询、OSS、SignalR、备份回滚、事件订阅 | [执行流程](https://github.com/GeneralLibrary/GeneralUpdate/blob/master/docs/core-execution-flow.md) |
| [Differential](src/Center/Samples/Differential) | 单文件差分、目录管线、补丁元数据、GUBUNDLE1 容器 | [官方测试](https://github.com/GeneralLibrary/GeneralUpdate/tree/master/tests/DifferentialTest) |
| [Extension](src/Center/Samples/Extension) | 插件生命周期、插件事件订阅 | [扩展系统指南](https://github.com/GeneralLibrary/GeneralUpdate/blob/master/docs/extension-system.md) |
| [Bowl](src/Center/Samples/Bowl) | Normal 模式监控、Upgrade 自动回滚、DumpType 体积对比 | [Bowl 仓库](https://github.com/GeneralLibrary/Bowl) |
| [GeneralZip](src/Center/Samples/Zip) | 压缩校验解压、格式对比、加密、安全浏览、归档维护、特殊格式 | [GeneralZip 仓库](https://github.com/GeneralLibrary/GeneralZip) |
| [Drivelution](src/Center/Samples/Drivelution) | 驱动清单、驱动包校验、镜像续传、完整更新流水线、批量更新与备份保留 | [Drivelution 指南](website/docs/doc/GeneralUpdate.Drivelution.md) |
| [Native](src/Center/Samples/Native) | 用 Client/Upgrade 进程更新 Rust、Go、C++ 程序 | [升级器](src/Updater) · [原生程序](src/native) |

[标准更新示例](src/Center/Samples/Core/StandardUpdateSample.cs) 以 Client 身份调用 `SetSource` 和 `LaunchAsync`。请求的 `?inPlace` 使服务端仅返回 Upgrade 角色的全量包，走 Core 的 **Upgrade-only 原地更新**分支。在 v1 副本中实际应用 v2 并写回 `upgradeClientVersion`，不会退出或替换桌面应用。断点续传会让首次响应在中途断开，可对比开关前后的 `Range: bytes=…` 和 `206`。静默模式立即轮询，暂存完成即解除退出处理，不拉起外部升级程序。

`PatchFormatDetector` 是库内部类型，元数据页通过公开的 `PatchMetadata.Read` 调用它。插件页下载并校验构建时生成的 [HelloPlugin](src/HelloPlugin)，用 `AssemblyContextExtensionLoader` 执行入口，随后从 v1 升到 v2、回滚并卸载。

## Bowl 崩溃守护

三页均可停服运行，只会启动随应用发布的 [Bowl.TestPeer](src/Bowl.TestPeer)。它沿用上游测试对端的延时退出和 READY/GO 机制，支持 `--crash-after <秒>`、`--exit-ok`、`--crash-exitcode <退出码>`。Windows 子进程使用系统的 `RaiseFailFastException`，因为 CLR 的 `Environment.FailFast` 可能直接退出，不触发 ProcDump `-e`。捕获、报告、诊断与恢复均由 `BowlBootstrap.LaunchAsync` 完成。非零退出不一定产生 dump；`BowlResult.ExitCode` 是工具退出码，不是子进程退出码。

**依赖：** 当前嵌入式 API 在 Windows 和 Linux 均使用 Microsoft ProcDump，不会切换到独立宿主的 createdump 或 ExitCodeWatcher。Windows 请将 [ProcDump](https://learn.microsoft.com/sysinternals/downloads/procdump) 放入运行目录的 `Applications\Windows`（例如 x64 的 `bin\Debug\net10.0\Applications\Windows\procdump64.exe`），先单独运行查看许可。Linux 请将 [ProcDump for Linux](https://github.com/microsoft/ProcDump-for-Linux) 安装到 `PATH`。示例不分发工具或安装脚本。缺工具时以黄色提示：Windows 启动失败，无返回值；Linux 策略准备返回 null 时得到 `false / -1 / false`。超时也可能返回同样的值，不能据此断定缺工具。

**结果：** 日志上方的开关可切换产物预览。每次运行结束后清理 `fail/{version}` 等临时文件，只在内存中保留体积、报告和诊断预览，不上传。Windows 诊断包含驱动信息、系统信息文本节选和 EVTX 文件头，实际内容受系统权限影响。实测 ProcDump 11.0 支持 Full、Mini，但拒绝 Bowl 传入的 Heap 参数 `-mh`。对比页保留前两项实测体积，缺失项显示为横线。当前 Linux 策略不区分 dump 类型，也不导出 Windows 诊断。

`Normalize()` 默认为 Normal，只有 Upgrade 示例显式开启 `AutoRestore=true`，可查看 `restored.txt` 中的旧版本号和高亮的 `OnCrash` 回调。通常由 Core 的 RollbackManager 决策回滚。Bowl 侧的[宿主磁盘协议](https://github.com/GeneralLibrary/Bowl/blob/6603ae1d3420e96645d13ef924cc99ec0a1fa6b8/docs/protocol-v1.md)与[诊断发件箱](https://github.com/GeneralLibrary/Bowl/blob/6603ae1d3420e96645d13ef924cc99ec0a1fa6b8/docs/diagnostic-outbox.md)是不同的上报机制，示例不执行上报。

## GeneralZip 归档压缩

六页均可离线运行，直接调用 GeneralZip。首次进入时解包[上游示例](https://github.com/GeneralLibrary/GeneralZip/blob/5ab183727d18a22c588d0743829dedadddee11a0/samples/fixtures/sample.zip)（[MIT 许可](src/Center/Samples/Zip/GeneralZip.LICENSE)），在临时目录中补充多层文本、二进制文件、GBK 和边界检查素材。源路径留空即使用内置素材。门面通过 `options.Progress` 转发总体进度，阅读器示例另订阅 `EntryProgress`。三阶段中只有校验和解压返回 `ArchiveResult`。对比页用同一份 2 MiB 文件逐一实测可写格式，不套用[上游基准数据](https://github.com/GeneralLibrary/GeneralZip/blob/5ab183727d18a22c588d0743829dedadddee11a0/docs/BENCHMARKS.md)。

在 Ursa 对话框输入 `GeneralZip-Demo-2026`，也可故意输错。AES ZIP、[SM4-GM](https://github.com/GeneralLibrary/GeneralZip/blob/5ab183727d18a22c588d0743829dedadddee11a0/docs/CRYPTO-SPEC.md) 和 7z 通过 `PasswordRequired` 请求口令；加密 7z 文件名时，打开归档就可能触发事件。SM2 改用临时密钥对。浏览页可双击高亮条目或单击“预览”按钮从文件预览文本。使用键盘时，按 Tab 聚焦对应的“预览”按钮，再按 Enter 或空格键。`TestAll` 校验与预期的越界拒绝分开展示。维护页演示读出后重写；特殊格式页可展开 RAR、Brotli、GBK、分卷 ZIP 四张卡片。

状态条读取 `NativeCoreLoader.TryLoad()` 和注册表能力。ISO、CAB、RAR 只读。缺少 `generalzip_native` 时，ZIP、TAR、TAR.GZ、GZIP、CPIO 仍可写，AES 和 SM4 仍可用；SM2 **解密**依赖原生核的常数时间实现。要验证降级，可在临时发布副本中重命名 `runtimes/<RID>/native` 下的原生库，确保该进程未设置 `GENERALZIP_NATIVE`，再重新启动。

`GeneralZipVersion` 默认使用与 Core 依赖一致的 NuGet 1.0.0。`UseLocalGeneralUpdate=true` 同时切到 `D:\GitHub\GeneralZip`（可用 `-p:GeneralZipRoot=<源码目录>` 覆盖）。应用解析到本地项目（当前开发版 2.0.0），不同时加载两个版本，并复制该源码目录中已有的原生运行库。

## Drivelution 驱动更新

五页覆盖 GeneralUpdate.Drivelution（Windows 与 Linux）。**驱动清单**读取平台信息并枚举已安装驱动——Windows 走 `pnputil /enum-drivers`，Linux 走 `lsmod` 加 `modinfo`——全程只读。**驱动校验**通过 `GetDriversFromDirectoryAsync` 解析生成的驱动包（Windows 解析 INF，Linux 经 `dpkg-deb` 解析 `.deb`），随后运行 `ValidateAsync` 的 SHA256、签名者信任、操作系统与架构三道闸门，并用真实流水线跑一次演练；开关会先损坏副本以展示拒绝。占位 catalog 未签名，因此完整包的签名者闸门也是按设计被拒绝。

**下载与续传**驱动 `HttpNetworkDownloader`：内嵌服务端把首次传输在中途切断，请求转向镜像并以 HTTP `Range` / `206` 续传，文件只有在与发布的 SHA256 一致时才被接受。开关改为发布上一版的哈希，镜像即使传完也会被拒绝并删除文件。服务端地址使用 `localhost`，因为下载器拒绝字面回环 IP。

**更新流水线**运行真正的平台更新器（`WindowsGeneralDrivelution` / `LinuxGeneralDrivelution`），校验、备份、重试、回滚类全部为真实实现，但所有 `pnputil`/`dpkg` 调用都交给脚本化的 `ICommandRunner`：原始参数被逐条记录，应答来自内存中的驱动仓库，本机不会安装、导出、删除任何驱动，也不会重启。各场景对应不同 `UpdateStatus`：全新安装、演练、需要重启（`pnputil` 返回 3010，经 `RestartPromptCallback` 询问宿主）、增量升级后显式 `RollbackAsync`、已是最新而跳过、连接设备报告问题代码 10 后自动回滚、安装命令被拒并重试、超时。仓库/导出/3010 场景仅 Windows 可见；Linux 演练安装、演练、被拒（`dpkg -i` → `apt-get -f install` → `dpkg -r` 回滚）与超时。

**批量更新**用 `BatchUpdateAsync` 跑三个生成的驱动包：无论输入顺序或并行完成顺序如何，都按 `Metadata["Priority"]` 排序；开关将 `MaxDegreeOfParallelism` 设为 2。优先级最低的包失败（Windows 上是设备问题，Linux 上 `dpkg -i` 返回 1）并回滚，另外两个成功。随后 `ListBackupsAsync`、`BackupManifestStore.Pin` 与 `PurgeBackupsAsync` 演示保留策略：被 Pin 的备份不会随清理删除，只保留最新一份时它仍然留存。

驱动素材全部为生成内容而非真实驱动：Windows 是 INF 加占位的 `.cat`/`.sys` 字节，Linux 是最小可用 `.deb`（包含 `debian-binary`、`control.tar.gz`、`data.tar.gz` 的 ar 归档）。库的跟踪器首次使用时会替换进程级 `Trace.Listeners`；示例目录在启动时一次性接管它，关闭其文件与控制台监听，并把每次运行的消息转发到页面日志。

## 更新其他语言的程序

**Native** 分组的三页用与 .NET 应用相同的两个进程，更新不是 .NET 应用的程序。[Client](src/Updater/Client) 向服务端校验版本、下载更新包，并通过 Core 的 IPC 文件交给 [Upgrade](src/Updater/Upgrade)；Upgrade 校验哈希、把包解压到安装目录、把版本写回清单并重新启动程序。二者都是基于 Core 的小型 C# 可执行文件，随程序放在 `update` 目录。程序本身不链接任何东西，继续用自己的工具链发布：[Rust](src/native/rust) 与 [Go](src/native/go) 各发布一个可执行文件，[C++](src/native/cpp) 发布一个可执行文件加一个 DLL，更新包替换的正是这些文件。

任何语言的接入都只有一处：启动 `update/Client`，不等待它结束。程序通过环境变量 `GENERALUPDATE_UPDATEURL`、`GENERALUPDATE_REPORTURL`、`GENERALUPDATE_APPKEY` 传入服务端（升级器也接受 `--url`、`--report`、`--key`、`--install`），其余都由程序旁的 `generalupdate.manifest.json` 说明：`mainAppName`、`updateAppName`、`updatePath`，以及服务端用来选择更新包的 `productId`。

Core 从不停止被更新的宿主——.NET 宿主会自行退出。运行中的可执行文件在 Windows 上会锁住自身文件，因此 Upgrade 先等待：它的 `IUpdateHooks.OnBeforeUpdateAsync` 在安装目录创建 `generalupdate.stop`，给程序 5 秒时间自行退出，再关闭或结束剩余进程。示例程序轮询这个文件。关闭开关会以 `--ignore-stop` 启动程序，演示兜底路径：宽限期后进程被结束，更新照常应用。

每页把 1.0.0.0 的文件、清单和 `Updater` 目录（由示例中心从自身构建产物打包）部署到临时目录，以 `--check-update` 启动程序，并把整条链路的输出整理进时间线和实时日志：程序自身、`## client` / `## upgrade` 标记和 Core 的跟踪信息。随后逐文件比对安装结果与 2.0.0.0 发布文件的 SHA256，检查清单与 `--version`，等待成功上报，最后停止新版本。

[src/native/published](src/native/published) 随仓库提供每个程序 `win-x64` 与 `linux-x64` 各两个版本，运行示例不需要其他工具链。需要重新生成时，在 Windows 上运行 [build.ps1](src/native/build.ps1)，在 Linux 上运行 [build.sh](src/native/build.sh)，需要 cargo、Go 1.21 及以上，以及作为 C++ 编译器的 zig（`pip install ziglang` 即可）。

## 内嵌协议

[SampleServer](src/Server/SampleServer.cs) 是唯一服务端。[DemoAssets](src/Server/DemoAssets.cs) 从 `src/content_client` 和插件编译产物生成两版应用 ZIP、差分补丁、两版插件包、驱动包素材和 OSS 清单，并从 `src/native/published` 为每个原生程序生成一个全量包，由 `productId` 选择。请求忽略未知字段，缺失字段采用默认值。

| 方法与路径 | 契约 |
| --- | --- |
| `POST /Upgrade/Verification` | `{version, appType, appKey, platform, productId}` → `{code:200, body:VersionEntry[]}` |
| `POST /Upgrade/Report` | `{recordId, status, type}` → `{code:200, body:true}` |
| `GET /File/Download/{hash}/{name?}` | 按 SHA256 查找，支持 HTTP Range；末尾可选段用于命名下载文件 |
| `GET` 或 `POST /Extension/Query` | `ExtensionQueryDTO` → `HttpResponseDTO<PagedResultDTO<ExtensionDTO>>` |
| `GET /Extension/Download/{id}` | 默认最新插件 ZIP，也可指定 `HelloPlugin@1.0.0` |
| `/UpgradeHub` | SignalR 通过 `ReceiveMessage` 推送序列化的 `PushPayload` |
| `GET /oss/versions.json` | PascalCase 的 `OssVersionRecord[]`，附包大小 |

同时兼容 `/Update/Verification` 与 `/Update/Report`。本机模拟服务不用于生产部署。

## 新增示例只需两步

1. 在 `src/Center/Samples` 新建具有无参构造函数的 [ISample](src/Center/Samples/ISample.cs) 类，声明 `Category`、分类内唯一的短横线式 `Id`、`MinimumLibraryVersion` 和 `RequiresServer`。在 `ExecuteAsync` 直接调用公开 API，使用 `context.Step`、`context.Log`、`context.WorkPath` 和 `context.Token`。可用 `ParameterKey`、`DefaultParameter`、`SwitchKey` 定义表单。类头英文注释注明场景和官方文档路径。
2. 在 [Strings.json](src/Center/Resources/Strings.json) 和 [Strings.zh-Hans.json](src/Center/Resources/Strings.zh-Hans.json) 添加 `<分类小写>.<id>.title`、`.description` 和新步骤、开关的翻译。Lingua、反射导航和测试会自动发现，无需修改 Shell、路由或服务端。

## 构建与升级

Bowl 独立发布，版本由同一份 CPM 文件的 `GeneralUpdateBowlVersion` 管理。`UseLocalGeneralUpdate=true` 同时切换到 `D:\GitHub\Bowl`（可用 `-p:BowlRoot=<源码目录>` 覆盖）。[英文说明](README.md#build-and-upgrade)包含从 `6603ae1` 重建本地包的命令。构建时仅对 `export.bat` 副本规范化 Windows 行尾，避免 `cmd.exe` 误解析上游的 LF 脚本。

```sh
dotnet build
dotnet test src/Tests
dotnet run -p:UseLocalGeneralUpdate=true
```

根项目只负责启动桌面应用，保持 CPM 关闭。所有示例依赖版本集中在 [src/Directory.Packages.props](src/Directory.Packages.props)。公开 NuGet 的 10.5.0 缺少所需加载器和 API，因此默认 `PackageReference` 使用 `src/feed` 随附的 Apache-2.0 **开发快照**，不是公开发布的 11.0 正式版。无需本地主库。快照来自上游提交 [`7c0e133`](https://github.com/GeneralLibrary/GeneralUpdate/commit/7c0e133d0ae47488e272b731e8c5181000552363)，[英文说明](README.md#build-and-upgrade)列出了重打包命令。

本地开发开关默认引用 `D:\GitHub\GeneralUpdate`，可加 `-p:GeneralUpdateRoot=<源码目录>` 覆盖。开发版主库还包含 .NET 11 目标，还原时可能需要 .NET 11 SDK。更新 `GeneralUpdateVersion` 前，先对照 [Protocol.cs](src/Server/Protocol.cs) 比较主库 `VersionEntry`、`OssVersionRecord`、`PushPayload` 和 `ExtensionDTO`，再运行测试。示例最低版本按实际程序集判断，当前快照中的 Differential 为 10.6.0、Drivelution 为 10.5.0。

快照为上游补充了 [`SilentPollOrchestrator.Completion`](src/feed/silent-completion.patch)。`Stop()` 只停止调度，示例还会等当前轮询和事件分发结束，才允许下一个示例运行。源码模式用 Git 给 `obj` 下的编译副本应用同一补丁，不改动主库源码。上游提供该接口后即可移除补丁和[构建目标](src/feed/SilentCompletion.targets)。

[历史 UI 示例](UI) 和[文档站](website) 独立保留。相关项目：[GeneralUpdate.Tools](https://github.com/GeneralLibrary/GeneralUpdate.Tools) · [GeneralUpdate.Maui](https://github.com/GeneralLibrary/GeneralUpdate.Maui) · [技术支持](https://github.com/GeneralLibrary/GeneralUpdate/issues)。

Copyright 2025 Juster Zhu and contributors. [Apache License 2.0](LICENSE)。
