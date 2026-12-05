---
slug: releaselog
title: GeneralUpdate
authors: juster
tags: [log]
---

# 📒 发布日志

### 📍2026-12-05 — v11.0.0-beta.1

- **GeneralUpdate.Core 11.0.0（破坏性变更）**: 压缩管线整体重建于 [GeneralZip 1.0.0](https://github.com/GeneralLibrary/GeneralZip) 之上——从仅支持 ZIP 扩展到 15 种格式（zip / 7z / rar / tar / tar.gz / tar.bz2 / gz / bz2 / xz / zst / lz4 / br / cpio / iso / cab，其中 rar / iso / cab 只读），`Option.Format` 与服务端逐版本 `format` 字段共同决定打包格式；包文件名经 `NormalizeArchiveFileName` 统一解析，下载、校验、解压、清理各阶段始终指向同一文件（`release.tar` 以 ZIP 分发即全程 `release.zip`，不再出现 `release.tar.zip`）；新增**加密更新包密码**——服务端经版本 API 下发 AES-256-GCM 密文密码，客户端以 `AppSecretKey` 派生密钥在 net8.0+ 解密（`UpdateRequestBuilder.SetAppSecretKey`），OSS 版本文件的明文密码以 `passwordIsPlaintext` 标志直传不解密；不支持加密的格式自动跳过密码；新增 net9.0 / net11.0 目标框架
- **GeneralUpdate.Differential 10.6.0**: 新增**补丁完整性 footer**——新补丁携带 72 字节 `GUPATCH\x01` 尾部（基础文件与目标文件的 SHA256），应用时逐一验证，损坏的补丁转为 `PatchFormatException` 并触发全量回退；头部格式字节以 0x80 标志位显式版本化 seek 语义（旧客户端明确拒绝新补丁而非静默错应用），旧版无 footer 补丁（0x00–0x02）保持兼容；新增 **LZMA 压缩格式**（0x03，内嵌 LZMA SDK）与 **Brotli**（0x02，net8.0+）；新增 **GUBUNDLE1 多文件补丁容器**（单文件打包多补丁，条目数上限 100 万、路径穿越防护、逐条目 SHA256、原子解包）；diff/解压全链路支持取消（LZMA 压缩中亦可及时中断）
- **GeneralUpdate.Drivelution（生产化加固）**: 统一更新管线（权限检查 → 下载 → 版本检查 → 校验 → 备份 → 安装 → 验证），失败自动回滚覆盖全部失败路径——步骤返回失败、安装命令抛出（pnputil/dpkg 失败）、超时与取消均触发回滚；备份单位改为**整个驱动包目录**（INF/.ko 连同同目录与子目录的全部文件），拒绝备份目录与驱动包互相嵌套；备份清单（backup_manifest.json，逐文件 SHA256）+ install_state.json 支持精确回滚，保留率清理以 Pin 机制保护并行更新中仍需回滚的备份；签名信任白名单语义修正——仅配置指纹时不再放行任意签名，选项级信任（证书指纹/GPG 密钥）参与校验；`CommandRunner` 修复超时竞态（超时命令不再偶发返回成功结果）；Windows 驱动库感知备份/回滚（pnputil export/add/delete）与 Linux（depmod/modprobe、DKMS、dpkg/apt、rpm/dnf）；新增 Windows 验收门禁脚本（可判定"门禁未评估"）；`GeneralTracer` 桥接 `Microsoft.Extensions.Logging`
- **GeneralUpdate.Extension 11.0.0**: 新增**自动更新管线**——`CheckForUpdatesAsync` 检测可用更新，内建调度器（`AutoUpdateEnabled` / `AutoUpdateCheckInterval`）周期检查，自动更新设置可持久化到宿主设置文件；新增 **RSA 包签名校验**（`SigningPublicKey`，配置后未签名包拒绝安装）；新增**多版本并存**（`SideBySideVersions`，按版本目录安装 + `.active` 指针选择）与**版本回滚备份**（`PreviousVersionBackupsToKeep`，`RollbackToAsync`）；新增独立包 **GeneralUpdate.Extension.Loader 11.0.0**（net8.0+）——基于可回收 AssemblyLoadContext 的扩展加载/卸载，宿主契约程序集强制共享（扩展自带副本不影响激活），入口点构造失败按加载失败处理；下载队列支持失败重试（指数退避）与 HTTP Range 断点续传（校验 206 起始偏移）；查询传输自动回退（GET-with-body 失败转 POST）；路径名消毒（`../` 等相对组件中和）、跨进程目录锁、扩展包解压防护（zip-slip / zip 炸弹体积与条目上限）；`GeneralTracer` 支持 `ITraceSink` / `ILoggerFactory` 重定向，文件/控制台监听开关真正生效且不影响宿主监听器
- **CI/工程**: 全工作流补齐 .NET SDK 11（配合新目标框架）；Ubuntu 参与跨平台测试（含 DrivelutionTest）；Windows 驱动验收测试改为带原因的 Skip（未执行不会伪装成通过）
- **测试**: CoreTest 1192 / ExtensionTest 515（另 net48 冒烟 6） / DifferentialTest 228×2（net8+net10） / DrivelutionTest 361+2×2 全部通过

### 📍2026-11-20 — 更新自检与崩溃诊断体系（待发布）

*以下变更位于主仓库 `feature/diagnostics-server-contract-alignment` 分支（PR #538），尚未随版本发布；正式发布后此处将标注版本号。*

- **升级自检 + 失败自动回滚**: 更新落盘后对新版本执行自检——规则引擎内置进程启动校验（`ProcessLaunchRule`）、关键文件存在校验（`FilePresenceRule`）与确认文件协议（`AckFileRule`，宿主通过 `UpdateSelfCheck` API 写入 Ack）；验证失败由 `RollbackManager` 自动回滚（文件恢复、manifest 版本回写、UpgradeFail 标记），配合 `UpdateVerificationMarker` 生命周期管理与孤儿标记客户端兜底，闭环解决"更新完成 ≠ 应用可用"
- **崩溃诊断收集与上传**: 新增 Diagnostics 模块——诊断包生成（隐私黑名单过滤、体积上限）、schema-2 outbox 磁盘契约持久化与后台补传扫描；上传对齐 GeneralSpace `/Fault/UploadArtifact` 契约（multipart/form-data + manifest 头字段），幂等 GUID 服务端去重、2xx 后安全删除；失败归因随上报上送（自检报告 phase=Startup、回滚报告 phase=Rollback）
- **Bowl 组件外置化（架构调整）**: 原内嵌 `GeneralUpdate.Bowl` 类库、测试与专属资源迁移至独立仓库 [GeneralLibrary/Bowl](https://github.com/GeneralLibrary/Bowl) 单独部署维护，本仓库仅保留可选外部集成与真实宿主契约测试；Core 侧提供 `BowlLauncher.EnsureRunningAsync`（单实例 mutex 探测 + 分离启动），`Option.LaunchBowl` 默认关闭；未启用监护的应用无需部署 Bowl
- **外部监护与自检共存**: 活跃的外部 Bowl 监护拥有更新判定优先权，自检在受监护的运行中让位跳过；`SelfCheckEnabled` 与 `Monitoring.Enabled` 相互独立且默认关闭，默认流程与旧版行为一致；自检仅在未显式指定备份时自动开启备份联动
- **更新证据持久化**: 更新尝试现场（客户端与升级进程关联的失败证据）在应用目录之外持久化，文件应用以版本化监护就绪握手为门控，文件完成与启动观察分离；沿用旧版 HTTP 上报载荷，失败的上报保留待重试
- **更新管线加固**: 所有库内 await 路径加 `ConfigureAwait(false)`，UI 宿主阻塞 `.Result` 不再死锁更新；manifest 写入原子化（temp+move / `File.Replace`），杜绝半写状态驱动下一轮版本判定；服务端仅提供全量包时生成全量下载计划而非空计划崩溃；下载改用 64KB 缓冲并逐读重置空闲超时（stall 连接不再占用下载槽位）；`DiffPipeline` 以 O(1) 相对路径索引替代逐文件线性扫描、补丁决策复用 Compare 已算哈希、删除清单优先按相对路径匹配；`EventManager.RemoveListener` CAS 重试闭合并发移除竞态；IPC 解密遇损坏密文降级为 null 而非崩溃；`VersionService` 重试分类区分请求超时（可重试）与调用方取消（不重试）；28 处静态 `Process.Start` 收敛至 `ProcessLauncher` 包装
- **修复**: watchdog mutex 改为按文档全名（`Global\GeneralUpdate.Bowl.{key}`）探测——此前名称不匹配导致主程序每次启动都重复拉起守护进程；Client+Upgrade 多 track 同发时不再丢失任一 track 的全量包；自检原因上报前对配置凭据脱敏；启动判定上报增加 5 秒上限，上报服务不可达不阻塞恢复流程
- **测试**: CoreTest 1061 / ExtensionTest 367 / DifferentialTest 113 / DrivelutionTest 274 全部通过

### 📍2026-11-19 — v10.5.0

- **异常处理全面加固**: 审计修复 178 处 catch——链式回退失败不再误置 `AllPackagesSucceeded=true`（避免把失败版本记为已升级）；用户取消不再伪装成"SHA256 校验失败"结果；HTTP 超时恢复重试、调用方取消绝不重试；补丁应用改为原子 `File.Replace`（FAT32/exFAT 降级为覆盖复制），失败保留原文件并清理半写临时文件；扩展宿主依赖安装失败中止父安装；下载队列失败路径可观测、信号量释放增加 Dispose 竞态防护
- **Tracer 加固**: 日志系统自身绝不抛异常——监听器故障不再顶替调用方正在处理的异常；`TextTraceListener` 逐条 try/catch，瞬时写日志失败不再杀死日志线程（对 Bowl 守护进程致命）
- **静默路径补全 Trace**: 更新请求配置回退、IPC 加密失败、下载生命周期（启动/断点回退/失败）、DiffPipeline 逐文件失败、临时目录清理跳过、重试、权限/签名助手故障、Linux 包回退、扩展目录清理等此前静默的失败路径现在均有日志记录

### 📍2026-10-03 — GeneralUpdate.Avalonia v0.0.1-beta.10

- **GeneralUpdate.Avalonia.Android**: 版本校验改为**服务端查询式**（破坏性变更）——`ValidateAsync(currentVersion)` 不再接收 `UpdatePackageInfo`，组件按新增的 `UpdateServerOptions`（`RequestUrl`/`AppKey`/`AppType`/`Platform`/`ProductId`）自行请求服务端，并挑选最新的非冻结完整 APK；`UseJsonEndpoint = true` 时改为 GET 单个 `UpdatePackageInfo` JSON
- **GeneralUpdate.Avalonia.Android**: 新增 `IUpdatePackageSource` 抽象与默认实现 `HttpUpdatePackageClient`，自有版本接口可通过 `CreateDefault(options, packageSource: ...)` 直接替换，无需改造服务端
- **GeneralUpdate.Avalonia.Android**: 新增一体化入口 `PrepareUpdateAsync(currentVersion)`——在同一个操作锁内完成查询、版本比较、pre-check、下载与 SHA256 校验，返回 `UpdatePreparationResult.IsReadyToInstall`
- **GeneralUpdate.Avalonia.Android**: 新增**安装结果闭环**——`LaunchInstallerAsync` 拉起安装器前先原子写入 `InstallationRecord`（默认 `<FilesDir>/update/installation.json`，可用 `InstallationStateFilePath` 覆盖），配合 `CheckInstallationAsync` / `ResetInstallationAsync`、新增事件 `AddListenerInstallationConfirmed`、新增状态 `UpdateState.InstallationPending` / `Installed` 与抽象 `IInstallationStore` / `JsonFileInstallationStore`，解决"安装器已拉起 ≠ 安装成功"的确认问题
- **GeneralUpdate.Avalonia.Android**: 新增更新前回调 `AddListenerUpdatePrecheck(Func<UpdateInfoEventArgs, bool>)`，对齐 `GeneralUpdate.Core` 的 `CanSkip` 语义（返回 `true` 跳过、强制更新不调用）
- **GeneralUpdate.Avalonia.Android**: 新增内建提示消息本地化（`UpdateLanguage.English` / `Chinese`）、`AllowInsecureHttpDownloads`（默认拒绝明文 HTTP 下载）、速度平滑窗口配置；`CreateDefault` 新增 `packageSource` / `installationStore` 注入参数
- **GeneralUpdate.Avalonia.Android**: HTTP 传输加固——全局认证只发送给与验证端点同源的 HTTPS 下载地址、外部 `HttpClient` 所有权明确且 TLS/代理冲突显式抛 `ArgumentException`、瞬态 HEAD/GET/响应流错误重试续传、操作串行化与 `Dispose` 生命周期约定
- **文档**: 组件参考、执行流程与实战手册同步至 `v0.0.1-beta.10`（新增服务端查询协议、安装结果闭环、更新前回调、闭环验收清单等章节，中英文同步更新）

### 📍2026-09-19 — v10.5.0-rc.2

- **修复 #534**: `AddListenerUpdatePrecheck` 收到的版本信息丢失 `UpdateLog` 字段（PR #535）——服务端已下发 `updateLog`，却在 `VersionEntry` → `DownloadAsset` → `UpdateInfoEventArgs` 映射链路中被丢弃；`DownloadAsset` 新增 init-only `UpdateLog` 属性（既有构造签名不变），映射链路完整透传
- **修复 #536**: 下载统计与完成通知从未触发（PR #537）——Client/OSS 策略构造下载编排器时未传入进度事件桥，且事件桥本身不派发旧版统计事件，导致更新成功却收不到 `AddListenerMultiDownloadStatistics` / `AddListenerMultiDownloadCompleted` 回调；现两策略均向默认与注入的编排器传入同步事件桥，旧版统计与通用进度一并派发（速度/ETA 不可用时分别上报空串/0，统计事件保留版本上下文）

### 📍2026-06-24 — v10.5.0-rc.1

- **零配置 SetSource() API**: 自动从 manifest.json 获取更新源地址，无需在启动代码中硬编码 URL
- **manifest.json 自动发现**: 自动扫描 manifest.json 解析更新配置，简化多环境部署
- **IUpdateHooks 扩展点**: 新增生命周期钩子，可在下载前后、安装前后、出错时注入自定义逻辑
- **SSL/HttpClient 生命周期修复**: 解决长时间运行过程中 HttpClient 套接字耗尽和 SSL 证书验证问题
- **OSS 更新流程改进**: 更可靠的 OSS 更新交付，具备更好的错误恢复和进度上报
- **链式转全量回退策略**: 用数量优先启发式替代 80% 体积阈值，增量补丁过多时智能回退到全量包安装
- **Bowl → BowlBootstrap 重命名**: 明确崩溃守护进程的引导角色
- **CI/CD 可靠性修复**: 规范化版本号输入、修复 publish 工作流 fetch-depth、提升 Linux 测试稳定性

### 📍2026-06-21 — v10.5.0-beta.7

- chore：版本号升级至 v10.5.0-beta.7

### 📍2026-06-20 — v10.5.0-beta.6

- fix(core)：解决代码审计发现的 16 处问题——竞态条件、设计缺陷、胶水代码与性能问题
- feat(core)：PackageType 枚举迁移 + 链式/全量回退机制
- feat(core)：统一 HTTP 认证提供器 + 自定义请求头 + CVP 修复
- fix(core)：全量回退后跳过冗余的链式包
- fix(core)：消除所有 AOT 不兼容写法，支持 Native AOT
- fix：修复 CI 失败并处理 Copilot 评审意见
- feat：所有组件对齐 SemVer 2.0 进行版本比较 (#521)
- chore：版本号升级至 v10.5.0-beta.6 并修复 CI 流水线

### 📍2026-06-14

- **GeneralUpdate.Core**: 修复代码审计发现的 BSDIFF 溢出、Zip 路径遍历、ProcessExit 死锁、IPC 密钥硬编码等严重/高危安全问题；修复下载管道失败后继续启动 Upgrade 的错误行为；备份功能默认关闭（不再默认备份）；移除 UpgradeMode 透传字段；新增跨版本优先更新（CVP-first）策略，自动降级为链式更新
- **GeneralUpdate.Differential**: BSDIFF 溢出长度校验修复
- **GeneralUpdate.Bowl**: 修复 Trace Listener 生命周期问题
- **GeneralUpdate.Drivelution**: 修复策略生命周期问题
- **GeneralUpdate.Extension**: 修复 HubConnection 生命周期和 RetryPolicy 问题
- **GeneralUpdate.Avalonia.Android**: **首个公开发布** `v0.0.1-beta.9` — Avalonia Android APK 自动更新组件，提供版本对比、断点续传下载、SHA256 校验和 Package Installer 触发编排；支持 HMAC/Bearer/ApiKey/Basic 多协议认证
- **GeneralUpdate.Maui.Android**: **首个公开发布** `v0.0.1-beta.3` — MAUI Android APK 自动更新组件，提供 `ValidateAsync` + `ExecuteUpdateAsync` 双阶段 API、DI 容器集成、HTTP Range 断点续传和 SHA256 校验
- **GeneralUpdate.Tools**: 新增 Mobile 打包模块，支持 APK/AAB 文件解析（自动提取 AndroidManifest 元数据）、`dotnet publish` 项目构建、SHA256 计算、服务端上传和版本记录导出
- **文档**: 新增 GeneralUpdate.Avalonia.Android 和 GeneralUpdate.Maui.Android 完整组件参考文档（中英文）；新增 Avalonia/Maui Android 快速入门教程；Tools 文档补充 Mobile 模块和双发布流水线说明

### 📍2026-05-20 — v10.5.0-beta.2

- **GeneralUpdate.Core**: 统一 `GeneralUpdateBootstrap` 入口，合并原 ClientCore 和 Core 能力；新增 `SetSource()` 轻配置入口与 `generalupdate.manifest.json` 极简接入；重构下载子系统为可替换的 5 层模型（Source/Policy/Executor/Pipeline/Orchestrator）；扩展点体系增至 10 个可替换接口
- **GeneralUpdate.Bowl**: `BowlContext` 配置 API 稳定；优化 Windows/Linux/macOS ProcDump 集成
- **GeneralUpdate.Differential**: 稳定 `IBinaryDiffer` 抽象；BSDIFF 4.0 + Streaming HDiff 双算法；BZip2 / Deflate 压缩
- **GeneralUpdate.Drivelution**: 稳定跨平台驱动更新流水线；Windows pnputil / Linux insmod-dpkg-rpm / macOS kextload-installer
- **GeneralUpdate.Extension**: 稳定 `IExtensionHost` 抽象；Zip Slip 安全解压；拓扑排序依赖解析
- **文档**: 重构全部 5 个组件文档为统一模板；新增入门实战手册；新增软件外包服务页面
- **Samples**: Hub 示例浏览器 9 个场景覆盖完整更新/OSS/静默/推送/差分/压缩/扩展/Bowl/驱动

### 📍2026-04-10

- `GeneralClientBootstrap` 新增 `AddListenerUpdatePrecheck(Func<UpdateInfoEventArgs, bool>)`——统一入口，接收完整版本信息，返回 `true` 跳过 / `false` 继续；替代 `AddListenerUpdateInfo` + `SetCustomSkipOption` 组合使用。强制更新（`IsForcibly`）版本无视回调返回值始终继续
- 从 `GeneralClientBootstrap` 移除已弃用的 `SetCustomSkipOption`
- `GeneralClientBootstrap` 与 `GeneralUpdateBootstrap` 新增 `AddListenerUpdateInfo(Action<object, UpdateInfoEventArgs>)`——版本校验通过后立即派发；每条 `VersionInfo` 携带新的 `UpdateLog` 字段用于发布说明
- `GeneralClientBootstrap` 新增可选静默更新模式（`UpdateOption.EnableSilentUpdate`）——后台每 20 分钟轮询，静默准备更新包，宿主进程退出后才拉起更新程序
- 新增 `ConfiginfoBuilder`——`Configinfo` 零配置构建器；仅需 `UpdateUrl`、`Token`、`Scheme`，其余字段从 `.csproj` 文件与运行平台（Windows / Linux / macOS）自动探测
- `Configinfo` / `BaseConfigInfo` 新增 `DriverDirectory` 字段，经 `ConfigurationMapper`、`ProcessInfo`、`PipelineContext` 透传至 `DrivelutionMiddleware` 以支持驱动更新
- 从 `GeneralUpdateBootstrap` 移除 `SetFieldMappings`
- 全生命周期追踪（`GeneralTracer`）覆盖 `GeneralUpdate.Bowl`、`GeneralUpdate.Extension`、`GeneralUpdate.Core`、`GeneralUpdate.ClientCore` 与 `GeneralUpdate.Drivelution`
- 修复 `DefaultCleanMatcher.Match` 对不同目录下同名文件错误返回 `null` 的问题
- 修复 `BinaryHandler.Dirty` 遗留临时文件导致重复更新时补丁应用失败的问题

### 📍2026-01-06 10.0.0

- 适配 .NET 10 升级，并更新所引用组件的版本
- 支持 .NET 10 下通过 `dotnet run x.cs` 脚本化执行 GeneralUpdate
- 重构部分函数

### 📍2026-01-01 9.5.10

- 修复 `BinaryHandler` 中 `File.Move(_newfilePath, _oldfilePath)` 引发的文件占用问题
- 修复 Linux 上 `Environments.GetEnvironmentVariable("ProcessInfo")` 返回空值的问题
- 新增 Linux 上为更新文件设置可执行权限的功能
- 重构部分函数

## 📍2025-02-20 9.1.6

- 修复 OSS 模式在无需更新时直接终止当前进程的问题

## 📍2025-01-14 9.1.5

- 修复 LastVersion 取值不正确的问题

## 📍2025-01-13 9.1.4

- 修复 `Environment.SetEnvironmentVariable` 导致的执行缓慢问题
- 将以下 ClientCore 与 Core 公共文件加入黑名单（整个打包与升级过程中不会操作这些文件）：

```c#
"Microsoft.Bcl.AsyncInterfaces.dll",
"System.Collections.Immutable.dll", 
"System.IO.Pipelines.dll", 
"System.Text.Encodings.Web.dll",
"System.Text.Json.dll"
```

## 📍2025-01-05 Version 9.1.2

- 修复哈希校验异常后更新仍然继续的问题
- 从 Bowl / ClientCore / Core 中移除对 Common 与 Differential 组件的引用，解决相互升级时的 DLL 使用问题

- 说明：Common 与 Differential 组件今后仅在 GeneralUpdate 解决方案内更新迭代，不再在 NuGet 平台上更新。二者提供的能力将以源码文件引用的方式继续存在于 Bowl / ClientCore / Core 组件中，开发者无需再关心是否引用了 Common 与 Differential 组件

## 📍2025-01-04 9.1.0

- 新增跳过指定文件夹的功能（指定参数经 Client 与 Upgrade 传递）
- HTTP 请求头新增 Scheme 与 Token 参数
- 修复 OSS Samples 无法更新的问题
- 调整 OSS 功能：更新完成后不再删除更新包
- 修复 Samples 中只有 Client 更新、Upgrade 不更新的问题（循环更新源于本地版本号未变更）
- 全部 Samples 从 9.0.0 升级到 9.1.0

## 📍2024-11-28 9.0.0

- 全部组件升级至 C# 13 语法

- 优化、重构并简化代码，以最少的代码实现功能，降低代码阅读难度

- 简化 GeneralClientBootstrap 的输入参数复杂度

- 移除 Strategys 参数设置；策略已内置于组件中，自动推断操作系统平台切换更新策略，开发者无需再管理更新策略设置

- 新增驱动更新、备份与安装功能

- 优化自动升级流程，支持四类更新工作流：

  1. Client 需要升级，更新服务端也需要升级

  2. Client 不需要升级，更新服务端也不需要升级

  3. Client 不需要升级，更新服务端需要升级

  4. Client 需要升级，更新服务端不需要升级

- 更新失败时版本将记录在本地，回滚后后续尝试会跳过该失败版本

- GeneralUpdate 的 OSS 功能目前仅支持 Windows，且仅支持 zip 压缩格式

- 移除 GeneralUpdateOSS 的全部事件通知

- 引入 GeneralUpdate.Bowl 组件

- GeneralUpdate.Bowl 包含回滚、监控与 dump 导出功能（仅支持 Windows；Linux 支持将逐步加入）

- 引入 GeneralUpdate.Common 组件

- 移除 GeneralUpdate.Zip 组件

- 移除 GeneralUpdate.AspnetCore 组件

- 移除 MultiDownloadProgressChangedEvent，其通知内容并入 MultiDownloadStatisticsEvent

- 移除旧版功能，由 GeneralUpdate.Bowl 取代

- 移除 7z 压缩格式支持，现仅支持 zip 压缩

- 移除各工作模式下的 ProgressType 通知事件参数

- VersionHub 替换为 UpgradeHubService（推送功能）

- 组件内所有哈希值相关校验与生成统一更新为 SHA256 算法，移除 MD5 算法

- 新增更新前备份当前全部程序文件的功能

- 新增 Ubuntu 操作系统支持

- 兼容并支持 AOT 编译，移除或重构所有不利于 AOT 编译与使用的代码

- 所有组件版本号遵循 .NET Core 框架版本号，共享统一版本号而不再各自维护

- 更新 Sample 示例，支持使用 bat 脚本一键生成

- 修复 issues 中反馈的若干缺陷

- 将 GeneralUpdate.Maui.OSS 与 GeneralUpdate.OSS 类库迁移至新仓库 GeneralUpdate.Maui

- GeneralUpdate.Differential 移除对 GeneralUpdate.Zip 的引用及全部压缩包处理能力

- 新增升级过程上报服务端功能，状态包括待更新、更新失败、更新成功等

- 将 GeneralUpdate.Tools 重构为 Avalonia 版本，适配 Linux 操作系统上的差分补丁包创建

## 📍2023-08-05

企业产品上市前，功能测试至关重要。在许多公司，自动更新功能往往缺乏需求文档或业务说明等配套文档，这一点与其他产品功能不同。通常主要需求就是产品能够平滑或增量更新以节省带宽。对于经验不足的测试人员，这容易导致测试不充分或遗漏问题，进而引发大量故障。（这只是一种测试思路，并非专业测试指南，请批判性地参考。）

1. **测试版本升级顺序**

   假设所有客户当前都在使用 v1.0.0.0 版本，我们即将发布 v2.0.0.0。发布前两个版本都需要在测试环境中进行测试。

   - 下载更新包时
   - 文件更新过程中
   - 模拟程序中断、断网、断电、弱网、崩溃等情况

2. **加密文件无法升级**

   在 GeneralUpdate 中对两个版本提取二进制差分更新补丁时，加密文件可能无法被差分算法识别。建议将加密文件加入黑名单（SetBlacklist），或直接放入压缩包中。

3. **失败回滚还是重新升级？**

   这是企业非常关心的问题。自动更新带来诸多好处的同时，一次失败的更新可能导致客户端不可用，这一点至关重要。我计划在 GeneralUpdate 中增加两种策略来应对该问题。

   - **策略一：**
     升级前备份待更新的文件或目录。若更新失败，第二次启动时恢复备份文件，并禁用自动更新以防止恢复后再次更新。

   - **策略二：**
     这是我更倾向的方式。自动更新的本质是升级而非回滚。最初的想法是引入“遗言”机制：为应对更新过程中可能损坏文件的异常，程序应在每次更新后向服务端上报更新状态。若客户端 30 分钟内无响应，则视为破坏性更新失败（文件损坏）。每次启动时，升级程序读取上一次更新的状态，若上次更新失败，则自动下载并安装客户端整包（压缩包）。也可以引入更新守护进程，接收实时推送以自动完成下载与安装。

4. **项目结构调整**

   如果开发者对项目结构做出调整，例如基于 IoC 原则（如 Prism 框架）对客户端程序中的模块进行移动或重命名，更新后可能出现 IoC 容器找不到 DLL 的异常。更新过程中需考虑文件路径的变化，测试人员应主动询问此类变更。

5. **将最终测试作为闭环流程**

   这一点至关重要。如果过早测试自动更新，后续的缺陷修复或变更可能引入未知问题。因此建议将测试作为最终的闭环流程执行（特殊情况可酌情调整）。

6. **弱网环境测试**

   使用 NetLimiter、Clumsy 等工具模拟弱网环境。详细用法可参阅我的文章：[链接](https://mp.weixin.qq.com/s?__biz=MzI5MTg4NzIyNg==&mid=2247486705&idx=1&sn=b2eac543ea7f738bdbe8c3cc63da3488&chksm=ec088de4db7f04f25e5603d2309d61279b0f94ee6eef34129801755a86cf406f863896214b3c&token=1809721461&lang=zh_CN#rd)。

7. **灰度发布**

   发布版本前需要进行充分测试。

   - 对于客户量较大的情况，先进行小规模灰度发布，再向全部客户完整发布。
   - 灰度升级时避免将版本设为强制更新，让用户自行选择是否升级。

8. **定向升级**

   GeneralUpdate 目前支持通过 Signal R 接收最新版本更新推送。当多设备客户端中某台设备因硬件或软件环境问题出现异常时，需要进行定向修复。此时可采用一对一升级，对问题设备进行精确更新。

9. **旧配置与新版本的兼容性**

   当同一版本存在不同分支时，自动更新升级需考虑本地配置文件。若新版程序需要读取配置文件，不兼容的旧版配置可能引发问题。测试人员应关注该场景。

   为避免此类问题，可将频繁变化的配置存放在服务端、每次登录时读取，将稳定的配置存储在本地。

10. **自动化测试**

   为自动更新编写自动化测试脚本至关重要。在多分支、多版本的升级测试中，它可以节省时间并提高准确性。

## 📍2023-07-23

开发者提问：

1. **更新过程中如果出现断网、断电、电脑死机、突然蓝屏或程序卡死等意外情况，导致应用未能正常更新或无法正常启动，该怎么办？更新程序能否回滚到上一版本？**

   **答：** 该问题可以分为两部分：

   (1) 遇到意外情况时，可以尝试重启应用，从断点恢复更新下载。目前若更新过程中文件损坏，只能重新安装。未来我们计划引入一种机制，处理因更新异常导致客户端无法启动的情况。

   (2) 无法回滚。自动更新程序的核心目的是完成更新，回滚可能使更新失去意义。更好的做法是快速定位问题并紧急发布安全的更新包，让客户端逐步更新直至成功。

2. **如果更新包本身存在问题（如文件异常），导致更新后程序无法启动，能否回滚或备份？**

   **答：** 不能。版本发布前必须进行全面测试；对于客户量较大的情况，应先进行小规模灰度发布，确认无问题后再向全部客户推送。

3. **如果客户端本地存储了一些数据文件，更新时既需要新增内容又希望保留原有数据（例如更新 SQLite .db 文件而不覆盖旧的 .db 文件），如何解决？增量更新能处理这类文件吗？**

   **答：** 我们此前开发过该功能，但效果不理想，已暂时中止，需要重新设计后才会恢复。目前组件的能力无法解决该问题，只能覆盖。增量更新也难以有效处理这种情况。

## 📍2023-04-23

### 技术更新概览

**新功能：黑名单功能，以及面向 Windows 与 .NET MAUI Android 版本的 OSS 支持**

本次更新以缺陷修复为核心，并对各组件的事件管理通知系统进行了完整重构。

#### 发布详情

| 组件名称                   | 旧版本        | 新版本        | 状态    |
| -------------------------- | ------------- | ------------- | ------- |
| GeneralUpdate.AspNetCore   | 1.4.1         | -             | -       |
| GeneralUpdate.ClientCore   | 2.8.9         | 2.12.9        | 更新    |
| GeneralUpdate.Core         | 4.11.18       | 4.14.18       | 更新    |
| GeneralUpdate.Differential | 1.3.0         | 1.4.1         | 更新    |
| GeneralUpdate.Zip          | 1.3.0         | -             | -       |
| GeneralUpdate.Tool         | 2.2.5         | 2.3.5         | 更新    |
| GeneralUpdate.Single       | 1.0.0         | -             | -       |
| GeneralUpdate.Maui.OSS     | 1.0.0         | 1.0.0         | 新增    |

#### 组件更新

**1. GeneralUpdate.ClientCore**

- 新增 OSS 更新功能。
- 引入黑名单功能。
- 以全新的事件管理机制重构事件系统。
- 修复增量包只能识别新增、无法识别删除的问题。

**2. GeneralUpdate.Core**

- 新增 OSS 更新功能。
- 以全新的事件管理机制重构事件系统。
- 修复增量包只能识别新增、无法识别删除的问题。

**3. GeneralUpdate.Differential**

- 修复增量包只能识别新增、无法识别删除的问题。

#### GeneralUpdate.ClientCore 与 GeneralUpdate.Core 的变更

1. **事件订阅机制**
   - 事件订阅机制已重构：不再使用 `event +=`，改由 `EventManager` 统一管理。开发者所需代码改动极小，组件通过组合优于继承的方式精简了代码量。

2. **黑名单管理**
   - 新增 `SetBlacklist` 方法管理不希望被更新的文件。组件内置默认黑名单文件：`{ "Newtonsoft.Json.dll" }` 与默认黑名单扩展名：`{ ".patch", ".7z", ".zip", ".rar", ".tar" , ".json" }`。

```csharp
Task.Run(async () =>
{
    var configinfo = GetWindowsConfiginfo();
    var generalClientBootstrap = await new GeneralClientBootstrap()
        .AddListenerMultiDownloadProgress(OnMultiDownloadProgressChanged)
        .AddListenerMultiDownloadStatistics(OnMultiDownloadStatistics)
        .AddListenerMultiDownloadCompleted(OnMultiDownloadCompleted)
        .AddListenerMultiAllDownloadCompleted(OnMultiAllDownloadCompleted)
        .AddListenerMultiDownloadError(OnMultiDownloadError)
        .AddListenerException(OnException)
        .Config(configinfo)
        .Option(UpdateOption.DownloadTimeOut, 60)
        .Option(UpdateOption.Encoding, Encoding.Default)
        .Option(UpdateOption.Format, Format.ZIP)
        .Strategy<WindowsStrategy>()
        .SetCustomOption(ShowCustomOption)
        .SetBlacklist(GetBlackFiles(), GetBlackFormats())
        .LaunchTaskAsync();
});
```

#### 全新的 OSS 功能

**OSS（对象存储服务）** 对后端开发者并不陌生，由阿里云 OSS、腾讯云 COS、华为云 OBS 等主流云服务商提供。更新组件借鉴 OSS 进行命名与功能设计，开发者可以直观理解其用途。

**GeneralUpdate.OSS 工作原理：**

1. 照常准备 `version.json` 配置文件与更新文件（`update.zip`）。

```json
[
  {
    "PubTime": 1680443321,
    "Name": "generalupdate.ossclient",
    "MD5": "9bf414990a67e74f11752d03f49b15d8",
    "Version": "1.0.4",
    "Url": "http://192.168.50.203/update.zip"
  },
  {
    "PubTime": 1680444916,
    "Name": "generalupdate.ossclient",
    "MD5": "JXC122DFXCZXZNMRFf11752d03f49b15d8",
    "Version": "1.0.5",
    "Url": "http://192.168.50.203/update2.zip"
  }
]
```

2. 客户端启动时向 OSS 服务端或文件服务器请求下载 `version.json` 文件。
3. 下载后解析版本信息，判断是否需要更新；若需要，则将信息经进程传递启动 `Upgrade`（客户端自行关闭）。
4. `Upgrade` 随后下载 `update.zip`，解压并覆盖本地文件。
5. 更新完成后 `Upgrade` 重启客户端并自行退出，更新结束。

与 GeneralUpdateBootstrap 相比，**GeneralUpdateOSS** 更易用：它下载 `version.json` 并按其内容进行增量更新。

#### 快速开始

**Client（主客户端）代码示例：**

```csharp
Task.Run(async () =>
{
    var url = "http://192.168.50.203";
    var appName = "GeneralUpdate.Client";
    var version = "1.0.0.0";
    var versionFileName = "version.json";
    ParamsOSS @params = new ParamsOSS(url, appName, version, versionFileName);
    await GeneralClientOSS.Start(@params);
});
```

**Upgrade（升级辅助程序）代码示例：**

```csharp
private static void Main(string[] args)
{
    Task.Run(async () =>
    {
        ParamsOSS @params = SerializeUtil.Deserialize<ParamsOSS>(args[0]);
        await GeneralUpdateOSS.Start<OSSStrategy>(@params, Encoding.Default);
    });
}
```

**事件通知订阅：**

```csharp
GeneralUpdateOSS.AddListenerMultiDownloadStatistics(OnMultiDownloadStatistics);

private static void OnMultiDownloadStatistics(object sender, MultiDownloadStatisticsEventArgs e)
{
    Console.WriteLine($" {e.Speed} , {e.Remaining.ToShortTimeString()}");
}
```

#### .NET MAUI OSS

MAUI OSS 功能与上述 OSS 类似，但专门面向 .NET MAUI，聚焦 Android 平台。

1. 准备 `version.json` 配置文件与更新文件（`update.apk`），即新版本的 APK。

```json
{
  "PubTime": 1680444916,
  "Name": "com.companyname.generalupdate.ossclient",
  "MD5": "9bf414990a67e74f11752d03f49b15d8",
  "Version": "1.0.5",
  "Url": "http://192.168.50.203/com.companyname.generalupdate.ossclient.apk"
}
```

2. 客户端启动时向 OSS 服务端或文件服务器请求下载 `version.json` 文件。
3. 下载后解析版本信息，判断是否需要更新。
4. 若需要更新，则下载 `update.apk`。
5. 下载完成后由 Android 系统处理安装，新版本应用随即运行。

**快速开始：**

```csharp
string url = "http://192.168.50.203";
string appName = "MainApplication.exe";
string currentVersion = "1.1.1.1";
string versionFileName = "versions.json";
GeneralUpdateOSS.AddListenerDownloadProcess(OnOSSDownload);
GeneralUpdateOSS.AddListenerException(OnException);
await GeneralUpdateOSS.Start<Strategy>(new ParamsAndroid(url, appName, "123456789", currentVersion, versionFileName));
```

**事件通知订阅：**

```csharp
GeneralUpdateOSS.AddListenerDownloadProcess(OnOSSDownload);
GeneralUpdateOSS.AddListenerException(OnException);

private void OnOSSDownload(object sender, OSSDownloadArgs e)
{
    Console.WriteLine($"{e.ReadLength},{e.TotalLength}");
}

private void OnException(object sender, ExceptionEventArgs exception)
{
    Console.WriteLine(exception.Exception.Message);
}
```

**.NET MAUI Android 相关问题的指导文章：**

- [.NET MAUI Android 博客文章](https://www.cnblogs.com/MASA/p/16612541.html)
- [Microsoft 关于 .NET MAUI Android 部署的文档](https://learn.microsoft.com/zh-cn/dotnet/maui/android/deployment/?view=net-maui-7.0)
- [Stack Overflow：Android 8 Cleartext HTTP Traffic Not Permitted](https://stackoverflow.com/questions/45940861/android-8-cleartext-http-traffic-not-permitted)
- [有道云笔记](https://note.youdao.com/ynoteshare/mobile.html?id=5c5d5cf8fe1d67419b09024255ff239c)

**当前测试设备与平台：**

1. 华为荣耀 Px30（非鸿蒙）——可正常运行。
2. Pixel 5 上的 Visual Studio 2022 Preview —— API 33（Android 13.0 - API 33）——可正常运行。

## 📍2023-01-17

### 开源项目重组

我们已在 GitHub 与 Gitee 平台建立 "General" 开源组织。有重大代码贡献的贡献者将获邀加入该组织并获得奖励。

原 GeneralUpdate 项目已拆分为三个独立项目：

1. **Gitee 上的 GeneralLibrary：**
   - 组织主页面：[GeneralLibrary](https://gitee.com/GeneralLibrary)

2. **GeneralLibrary 下的项目：**
   - **自动更新项目：** [GeneralUpdate](https://gitee.com/GeneralLibrary/GeneralUpdate)
   - **差分补丁打包工具：** [GeneralUpdate.Tools](https://gitee.com/GeneralLibrary/GeneralUpdate.Tools)
   - **使用示例：** [GeneralUpdate-Samples](https://gitee.com/GeneralLibrary/GeneralUpdate-Samples)

## 📍2022-10-09

发布说明

| 组件名称                   | 旧版本        | 新版本        | 状态   |
| -------------------------- | ------------- | ------------- | ------ |
| GeneralUpdate.AspNetCore   | 1.1.0         | 1.4.1         | 正常   |
| GeneralUpdate.ClientCore   | 2.3.6         | 2.8.9         | 正常   |
| GeneralUpdate.Core         | 4.10.12       | 4.11.18       | 正常   |
| GeneralUpdate.Differential | 1.0.0         | 1.3.0         | 正常   |
| GeneralUpdate.Zip          | 1.0.0         | 1.3.0         | 正常   |
| GeneralUpdate.Tool         | 1.0.0         | 2.1.5         | 正常   |
| GeneralUpdate.Single       | 1.0.0         | -             | 正常   |

**[1] 组件 GeneralUpdate.AspNetCore**

1. 重构：将原先的版本与校验方法合并为单一的 Update 方法，完成版本校验并返回更新信息。
2. 新增：增加上传方法，支持 GeneralUpdate.PacktTool 的自动上传发布功能。该方法完成版本信息的存储以及更新包在文件服务器上的存放。
3. 新增：增加推送方法，支持服务端服务之间向客户端即时推送重要版本或更新，调用一次即通过 Signal R 推送更新信息。

**[2] 组件 GeneralUpdate.ClientCore**

1. 修复：解决 AutoUpdate.Core 与 AutoUpdate.ClientCore 的文件冲突问题。
2. 修复：解决组件无需更新时的报错。
3. 重构：更新机制支持多操作系统平台。
4. 重构：重构版本校验机制。
5. 新增：MAUI 的配置适配 —— Windows 机器。
6. 修复：主程序已是最新时应先进行判断，避免不必要地拉起升级程序。
7. 重构：配置方法签名由 `public GeneralClientBootstrap Config(ClientParmeter info)` 改为 `public GeneralClientBootstrap Config(Configinfo info)`，移除 validaterul 与 versionurl 字段。
8. 新增：增加由用户自定义决定是否跳过本次更新的方法（Task 版本）。
9. 新增：更新配置增加枚举，将原来的字符串 ".zip" 改为枚举 Format.ZIP，避免用户输入错误。

**[3] 组件 GeneralUpdate.Core**

1. 重构：更新机制支持多操作系统平台。
2. 重构：重构版本校验机制。
3. 修复：主程序已是最新时应先进行判断，避免不必要地拉起升级程序。
4. 修复："GeneralUpdate.Core\Utils\FileUtil.cs" 中 GetFileMD5 函数的缺陷。
5. 修复：多级目录结构更新失败的问题。
6. 新增：更新系统中增加唯一客户端标识。
7. 下线：JSON 配置文件更新功能将直接覆盖。重构完成后重新上线。影响范围包括：
   - 用户建议。
   - 错误报告。
8. 调研：在 Mac 环境下正常运行的可行性。
9. 修复："GeneralUpdate\src\GeneralUpdate.Core\Download\AbstractTask.cs" 第 143 行的缺陷。

**[4] 组件 GeneralUpdate.Differential**

- 重构：递归搜索待更新文件，防止更新检测遗漏；新增树形结构管理更新文件的目录结构。
- 修复：此前只能更新第一层文件的缺陷，现可递归更新所有目录与子目录。
- 修复：打包工具包含同名但扩展名不同的两个文件时的报错。

**[5] 组件 GeneralUpdate.Zip**

1. 修复：文件压缩相关的若干问题。
2. 修复：Word 文件乱码问题。
3. 修复：在 C:\Program Files (x86) 解压已下载包时的权限问题。

**[6] GeneralUpdate.PacketTool**

1. 修复：打包工具打包时未考虑子文件夹的问题。
2. 重构：重构文件功能体系。
3. 重构：打包工具迁移至 MAUI。
4. 新增：GeneralUpdate.Tool 增加上传功能。
5. 修复：仅修改文件内容时 PacketTool 打包功能失效的问题。
6. 修复：文件解压后中文文件名乱码的问题。

**[7] 测试用例与示例代码**

示例代码：
- src/GeneralUpdate.Api/Program.cs
- src/GeneralUpdate.Client/MainPage.xaml.cs
- src/GeneralUpdate.Upgrad/Program.cs

测试用例（仍在完善中）：
- src/TestClientCore/UnitTest1.cs
- src/TestDifferential/UnitTest1.cs
- src/TestMD5/UnitTest1.cs
- src/TestService/Program.cs
- src/TestZIP/UnitTest1.cs

## 📍2022-04-03

(1) 主程序是否支持与更新程序相互升级？

答：支持。

(2) 开发者是否需要编写代码来管理进程关闭时机或其他代码？

答：不需要。组件已经考虑了整个更新流程，除组件代码外，开发者无需编写任何额外的辅助代码。

(3) 更新程序是否需要与主程序位于同一目录？

答：需要。但请确保更新程序不引用主程序的任何代码，否则更新会失败。

(4) 更新完成后，更新包的补丁文件会被删除吗？

答：会。组件确保更新后文件列表干净，避免冗余文件与不必要的磁盘占用。

(5) 能否在服务端使用，例如服务之间的升级？

答：理论上支持，不过作者本人未这样使用过。有反馈表明部分用户这样做过。本分享主要面向 C/S 架构场景。

(6) 如何获取更新包的 MD5 校验值？

答：使用源码中的 AutoUpdate.MD5 项目。

(7) 如何创建更新包？

答：使用 GeneralUpdate.PacketTool 生成。打包好的安装程序可在源码仓库的 release 区找到。

(8) 如何进一步了解组件的其他方面？

答：可通过官方网站、相关 QQ 群，或在 Gitee / GitHub issues 上与我讨论。

(9) 在 C:\Program Files (x86) 解压下载包时权限不足如何处理？

答：[issue 链接](https://gitee.com/Juster-zhu/GeneralUpdate/issues/I4ZKQ4)

(10) 更新文件较小时，下载速度显示为 0B/S。

答：[issue 链接](https://gitee.com/Juster-zhu/GeneralUpdate/issues/I3POMG)

## 📍2022-03-23

说明

- 在线帮助文档：[http://justerzhu.cn/](http://justerzhu.cn/)（后续将按组件拆分为独立文档）
- NuGet 版本标准参考：[NuGet 包版本控制](https://docs.microsoft.com/en-us/nuget/concepts/package-versioning)
- 应用程序程序集版本标准参考：[程序集版本控制](https://docs.microsoft.com/en-us/dotnet/standard/assembly/versioning)（组件更新的客户端程序本质上是贵公司的产品，组件的操作将遵循该标准。）
- 本次版本包含大量变更，并非平滑升级（若稳定性至关重要或不希望做改动，请谨慎使用）。项目正逐步趋于稳定，后续更新将以平滑升级为目标，避免开发者再做修改。
- 若出现"严重失误"（如更新包内容有误或更新过程中的意外事件），目前不支持回滚。当前解决方案：(1) 重新请求更新；(2) 通过推送机制下发紧急修复更新包。
- 关于"不回滚"的问题，如果你有更好的方案，欢迎在 issues 中分享你的想法。目前社区有两种观点：(1) 遇到意外情况时，组件应将本地程序回滚到上一版本，即使更新失败也保证可用性。(2) 更新组件的目的是推动程序到达新版本、使发布生效；若更新失败应继续尝试直至成功——只进不退。

发布内容

先来看本次大版本的版本号与变更内容（共 8 个部分）。

| 组件名称                   | 旧版本        | 新版本        | 状态    |
| -------------------------- | ------------- | ------------- | ------- |
| GeneralUpdate.AspNetCore   | 1.0.0         | 1.1.0         | 正常    |
| GeneralUpdate.ClientCore   | 1.1.2         | 2.3.6         | 正常    |
| GeneralUpdate.Core         | 3.6.10        | 4.10.12       | 正常    |
| GeneralUpdate.Differential | -             | 1.0.0         | 正常    |
| GeneralUpdate.Common       | 1.0.0         | -             | 已移除  |

**[1] 组件 GeneralUpdate.AspNetCore**

1. [新增] 通过 VersionHub 对象新增最新版本推送功能，主要用于临时推送紧急缺陷修复版本。

```csharp
var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<IUpdateService, GeneralUpdateService>();
builder.Services.AddSignalR();
var app = builder.Build();

app.MapHub<VersionHub>("/versionhub");

app.Use(async (context, next) =>
{
   var hubContext = context.RequestServices.GetRequiredService<IHubContext<VersionHub>>();
   await CommonHubContextMethod((IHubContext)hubContext);
   if (next != null)
  {
       await next.Invoke();
  }
});

async Task CommonHubContextMethod(IHubContext context)
{
   await context.Clients.All.SendAsync("clientMethod", "");
}
```

**[2] 组件 GeneralUpdate.ClientCore**

1. [新增] GeneralClientBootstrap 的配置方法重载，简化为只需远程服务器地址（如 http://127.0.0.1）与更新程序名，参数由组件内部自动获取，减少开发者在参数上的负担。

```csharp
public GeneralClientBootstrap Config(string url, string appName = "AutoUpdate.Core");
```

2. [新增] 通过 VersionHub 对象新增最新版本接收推送功能，主要用于临时接收紧急缺陷修复版本，可在 GetMessage 回调函数中进行更新操作。

```csharp
VersionHub<string>.Instance.Subscribe($"{ baseUrl }/{ hubName }", "TESTNAME", new Action<string>(GetMessage));
```

**[3] 组件 GeneralUpdate.Core**

1. [修复] 修复断网导致下载中断后，超时期满仍未抛出异常的问题。
2. [重构] 重构多任务下载设计。
3. [修复] 修复 FileUtil.Update32Or64Libs 在特定条件下抛出异常的问题。
4. [重构] 重构默认更新策略设计。
5. [新增] 通过 VersionHub 对象新增最新版本接收推送功能，主要用于临时接收紧急缺陷修复版本，可在 GetMessage 回调函数中进行更新操作。

```csharp
VersionHub<string>.Instance.Subscribe($"{ baseUrl }/{ hubName }", "TESTNAME", new Action<string>(GetMessage));
```

6. [新增] 支持解压 7z 压缩文件。
7. [移除] 移除 GeneralUpdate.Core 与 GeneralUpdate.ClientCore 之间的重复代码，通过链接文件解决冗余。
8. [新增] 支持增量更新。例如只更新了一个文件，则只打包该文件。
9. [新增] 支持二进制差分功能。例如修改 temp.dll 生成新版本时，将根据新旧版本差异生成 .patch 文件。正常项目迭代下，该 .patch 文件通常只有几 KB；结合 7z 的高压缩率，更新包体积可降到最低，节省带宽与流量。注意：若新版本新增了文件，这些文件会原样打入更新包。

**[4] 组件 [新增] GeneralUpdate.Differential**

GeneralUpdate 中新增 Differential 组件，主要提供以下功能：

1. [新增] 支持二进制差分更新，生成 .patch 文件。
2. [新增] 支持增量更新。例如版本 1.1.1.1 原有 10 个文件，本次发布修改了其中 3 个，则只打包修改的文件。
3. [新增] 更新配置文件（当前仅支持层级为 1 的 .json 配置文件）。例如客户端程序使用 .json 文件作为配置文件，更新配置文件时会保留原有配置内容。假设客户端原配置文件（.json）内容为：

```json
{
  "ip":"123456789",
  "port":9999
}
```

服务端新配置文件结构为：

```json
{
  "ip":"0",
  "port":0,
  "path":"c://"
}
```

"path" 字段将更新进客户端本地配置文件，并保留原有内容，结果如下：

```json
{
  "ip":"123456789",
  "port":9999,
  "path":"c://"
}
```

**[5] 组件 GeneralUpdate.Zip**

1. [重构] 重构压缩组件设计，支持 .zip 与 .7z 归档格式。
2. [新增] 增加 7z 解压功能。

**[6] 组件 [移除] GeneralUpdate.Common**

1. 移除该组件，解除 GeneralUpdate.Core 与 GeneralUpdate.ClientCore 的耦合——就当前版本而言它已无存在的必要。

**[7] 组件 GeneralUpdate.Single**

本版本无功能更新。

**[8] 测试用例示例**

为简化开发者在验证与测试期间编写测试用例的工作，GeneralUpdate 解决方案中新增了以下测试用例：

- AutoUpdate.ClientCore
- AutoUpdate.Core
- AutoUpdate.MD5
- AutoUpdate.Differential
- AutoUpdate.ZIP
- AutoUpdate.MinimalService
- AutoUpdate.Test

## 📍2022-02-16

当前框架支持

理论支持：[Microsoft .NET Standard 文档](https://docs.microsoft.com/en-us/dotnet/standard/net-standard)

| 框架名称                              | 支持状态          |
| ------------------------------------- | ----------------- |
| .NET Core 2.0                         | 支持              |
| .NET 5, 6, 7                          | 支持              |
| .NET Framework 4.6.1                  | 支持              |
| Mono 5.4                              | 理论支持，未验证  |
| Xamarin.iOS                           | 理论支持，未验证  |
| Xamarin.Mac                           | 理论支持，未验证  |
| Xamarin.Android                       | 理论支持，未验证  |
| Universal Windows Platform 10.0.16299 | 理论支持，未验证  |
| Unity 2018.1                          | 理论支持，未验证  |

| UI 框架名称       | 支持状态             |
| ----------------- | -------------------- |
| WPF               | 支持                 |
| UWP               | 未验证，等待反馈     |
| MAUI              | 暂不支持，正在适配   |
| Avalonia          | 未验证，等待反馈     |
| WinUI             | 未验证，等待反馈     |
| Console           | 支持                 |

| 操作系统名称 | 支持状态 |
| ------------ | -------- |
| Windows      | 支持     |
| Linux        | 未验证   |
| Mac          | 未验证   |
| iOS          | 不支持   |
| Android      | 不支持   |

## 📍2021-08-14

通知

- GeneralUpdate 网站预计使用 Blazor 开发，将介绍组件结构、更新流程、快速上手指南、参数说明等内容。

![Image](imgs/udpate_flow.jpg)

  1. 主程序启动时，检查更新程序自身是否需要更新。
  2. 若需要更新，上报更新程序的版本号并进行增量更新。
  3. 更新程序更新完成或无需更新后，检查主程序是否需要更新；若需要则拉起更新程序。
  4. 请求主程序的更新版本。
  5. 接收主版本的多个更新包并进行增量更新。
  6. 更新完成后关闭更新程序，启动主程序。

![Image](imgs/supporting_relationships.jpg)

- 上述更新与下载流程均支持断点续传与增量更新。
- 增量下载功能按版本发布日期排序，先更新较早的版本（详见源码中 SQL 脚本字段内容）。
- 增量下载实测最大更新内容为 1GB。

2. NuGet

- （新增）https://www.nuget.org/packages/GeneralUpdate.Common/
- （新增）https://www.nuget.org/packages/GeneralUpdate.ClientCore/
- （新增）https://www.nuget.org/packages/GeneralUpdate.AspNetCore/
- https://www.nuget.org/packages/GeneralUpdate.Zip/
- https://www.nuget.org/packages/GeneralUpdate.Single/
- （更新）https://www.nuget.org/packages/GeneralUpdate.Core/

3. Issues 与 Git / Gitee

欢迎在以下地址提交 issue。请尽量清晰描述异常或缺陷的成因与细节。排查周期为每周五。

- https://gitee.com/Juster-zhu/GeneralUpdate
- https://github.com/WELL-E/AutoUpdater/tree/autoupdate2
- https://github.com/WELL-E/AutoUpdater/issues
- https://gitee.com/Juster-zhu/GeneralUpdate/issues

4. 新增

- GeneralUpdate.Core 新增增量更新功能。
- GeneralUpdate.Core 引入新事件：ExceptionEvent、MutiDownloadStatisticsEvent、MutiDownloadErrorEvent、MutiDownloadCompletedEvent、MutiDownloadProgressEvent、MutiAllDownloadCompletedEvent。
- GeneralUpdate.Core 新增 RemoteAddressBase64 方法。
- 新增 ClientParameter 类，用于进程间通信在组件之间传递参数。
- 新增 GeneralUpdate.AspNetCore 组件，可根据更新类型提供更新版本信息并支持管道依赖注入；但数据库查询需要自行编写方法实现。
- 新增 GeneralUpdate.ClientCore 组件：
  - （1）可更新更新组件自身的版本。
  - （2）支持更新组件的增量更新（可同时下载多个更新包）。
  - （3）简化更新程序的启动，免去以往繁琐的启动与传参流程。
- 新增 GeneralUpdate.Common 组件。该类库整合组件内通用的类与辅助方法（该组件为必需项，更新频率极低，不建议打包进更新包）。
- 新增 MySQL 脚本，为 GeneralUpdate.AspNetCore 服务端创建 update_version 表。

5. 移除

- GeneralUpdate.Core 中所有通知事件统一替换为 MutiXXXXEvent。
- 从 GeneralUpdate.Core 移除 GeneralUpdateBootstrap 中用于进程传参的 RemoteAddress 方法。
- 移除更新失败回滚功能——在 C 盘回滚更新时曾因权限不足引发致命异常。该功能未来可能重新开放。

6. 修复

- 修复 HTTPS SSL 访问失败的问题。
- 修复其他 .NET Framework 版本中 begininvoke 事件注册相关的通知异常。
- 修正多处类名拼写错误。
- 移除若干 Model 类中多余的字段。

7. 快速开始

**（1）GeneralUpdate.ClientCore 示例**

```csharp
// 客户端版本
var mainVersion = "1.1.1";
var mianType = 1;

// 更新程序版本
clientParameter = new ClientParameter();
clientParameter.ClientVersion = "1.1.1";
clientParameter.ClientType = 2;
clientParameter.AppName = "AutoUpdate.ConsoleApp";
clientParameter.MainAppName = "AutoUpdate.Test";
clientParameter.InstallPath = @"D:\update_test";
clientParameter.UpdateLogUrl = "https://www.baidu.com/";
clientParameter.ValidateUrl = $"https://127.0.0.1:5001/api/update/getUpdateValidate/{ clientParameter.ClientType }/{ clientParameter.ClientVersion }";
clientParameter.UpdateUrl = $"https://127.0.0.1:5001/api/update/getUpdateVersions/{ clientParameter.ClientType }/{ clientParameter.ClientVersion }";
clientParameter.MainValidateUrl = $"https://127.0.0.1:5001/api/update/getUpdateValidate/{ mianType }/{ mainVersion }";
clientParameter.MainUpdateUrl = $"https://127.0.0.1:5001/api/update/getUpdateVersions/{ mianType }/{ mainVersion }";

generalClientBootstrap = new GeneralClientBootstrap();
generalClientBootstrap.MutiDownloadProgressChanged += OnMutiDownloadProgressChanged;
generalClientBootstrap.MutiDownloadStatistics += OnMutiDownloadStatistics;
generalClientBootstrap.MutiDownloadCompleted += OnMutiDownloadCompleted;
generalClientBootstrap.MutiAllDownloadCompleted += OnMutiAllDownloadCompleted;
generalClientBootstrap.MutiDownloadError += OnMutiDownloadError;
generalClientBootstrap.Exception += OnException;
generalClientBootstrap.Config(clientParameter).
    Strategy<ClientStrategy>();
await generalClientBootstrap.LaunchTaskAsync();
```

**（2）GeneralUpdate.Core 示例**

```csharp
static void Main(string[] args)
{
    var resultBase64 = args[0];
    var bootstrap = new GeneralUpdateBootstrap();
    bootstrap.Exception += OnException;
    bootstrap.MutiDownloadError += OnMutiDownloadError;
    bootstrap.MutiDownloadCompleted += OnMutiDownloadCompleted;
    bootstrap.MutiDownloadStatistics += OnMutiDownloadStatistics;
    bootstrap.MutiDownloadProgressChanged += OnMutiDownloadProgressChanged;
    bootstrap.MutiAllDownloadCompleted += OnMutiAllDownloadCompleted;
    bootstrap.Strategy<DefaultStrategy>().
        Option(UpdateOption.DownloadTimeOut, 60).
        RemoteAddressBase64(resultBase64).
        LaunchAsync();
}
```

**（3）GeneralUpdate.AspNetCore 示例**

```csharp
Startup.cs
public void ConfigureServices(IServiceCollection services)
{
    services.AddControllers();
    services.AddSingleton<IUpdateService, GeneralUpdateService>();
}

UpdateController.cs

private readonly ILogger<UpdateController> _logger;
private readonly IUpdateService _updateService;

public UpdateController(ILogger<UpdateController> logger, IUpdateService updateService)
{
    _logger = logger;
    _updateService = updateService;
}

/// <summary>
/// https://localhost:5001/api/update/getUpdateVersions/1/1.1.1
/// </summary>
/// <param name="clientType"> 1:ClientApp 2:UpdateApp</param>
/// <param name="clientVersion"></param>
/// <returns></returns>
[HttpGet("getUpdateVersions/{clientType}/{clientVersion}")]
public async Task<IActionResult> GetUpdateVersions(int clientType, string clientVersion)
{
    _logger.LogInformation("Client request 'GetUpdateVersions'.");
    var resultJson = await _updateService.UpdateVersionsTaskAsync(clientType, clientVersion, UpdateVersions);
    return Ok(resultJson);
}

/// <summary>
/// https://localhost:5001/api/update/getUpdateValidate/1/1.1.1
/// </summary>
/// <param name="clientType"> 1:ClientApp 2:UpdateApp</param>
/// <param name="clientVersion"></param>
/// <returns></returns>
[HttpGet("getUpdateValidate/{clientType}/{clientVersion}")]
public async Task<IActionResult> GetUpdateValidate(int clientType, string clientVersion)
{
    _logger.LogInformation("Client request 'GetUpdateValidate'.");
    var lastVersion = GetLastVersion();
    var resultJson = await _updateService.UpdateValidateTaskAsync(clientType, clientVersion, lastVersion, true, GetValidateInfos);
    return Ok(resultJson);
}
```

## 📍2021-03-18

声明

1. 本组件将支持以下框架开发的应用：.NET Framework 4.6.1、.NET Core 2.0 与 .NET 5。
2. GeneralUpdate.Single 组件目前仅支持 WPF 与 .NET Framework。

新增

1. GeneralUpdate.Core 3.2.1 版本引入更新失败回滚的新功能。
2. 新增 GeneralUpdate.Zip 1.0.0 组件，提供文件压缩与解压功能，可独立使用。

修复与调整

1. 修复多线程操作时事件未通知的问题。
2. 组件框架版本由 .NET Framework 4.5.2 变更为 .NET Standard 2.0。（支持的框架参考：https://docs.microsoft.com/en-us/dotnet/standard/net-standard）

移除

1. 移除对第三方组件 7zip 的依赖。
2. 移除 RegistryUtil 工具类。

GeneralUpdate 快速开始

```c#
        args = new string[6] {
            "0.0.0.0",
            "1.1.1.1",
            "https://github.com/WELL-E",
             "http://192.168.50.225:7000/update.zip",
             @"E:\PlatformPath",
            "509f0ede227de4a662763a4abe3d8470",
             };

        GeneralUpdateBootstrap bootstrap = new GeneralUpdateBootstrap();
        bootstrap.DownloadStatistics += OnDownloadStatistics;
        bootstrap.ProgressChanged += OnProgressChanged;
        bootstrap.Strategy<DefultStrategy>().
            Option(UpdateOption.Format, "zip").
            Option(UpdateOption.MainApp, "your application name").
            Option(UpdateOption.DownloadTimeOut,60).
            RemoteAddress(args).
            Launch();
```

## 📍2020-08-30

新增内容

1. 新版本中 GeneralUpdate.Core 2.1.0 新增断点续传下载支持。
2. 新版本中新增 GeneralUpdate.Single 1.0.0 组件，提供单例功能，防止自动更新程序多实例启动。

更新流程

1. 客户端程序启动后从服务端获取更新信息，解析并比较以判断是否需要更新。

2. 解析进程参数，如本地版本号、最新版本号、下载地址、解压路径、安装路径等。

3. 客户端程序拉起更新程序（GeneralUpdate）并自行关闭。

4. 自动更新程序（GeneralUpdate）根据传入的更新信息依次执行：(1) 下载；(2) MD5 校验；(3) 解压；(4) 删除更新文件；(5) 替换更新文件；(6) 关闭更新程序自身；(7) 启动客户端程序。

5. 更新完成。

进程间通信

```
using System;
using System.Diagnostics;
using System.ComponentModel;

namespace MyProcessSample
{
    class MyProcess
    {
        //此段代码来自于msdn
        // Opens the Internet Explorer application.
        void OpenApplication(string myFavoritesPath)
        {
            // Start Internet Explorer. Defaults to the home page.
            Process.Start("IExplore.exe");

            // Display the contents of the favorites folder in the browser.
            Process.Start(myFavoritesPath);
        }

        // Opens urls and .html documents using Internet Explorer.
        void OpenWithArguments()
        {
            // url's are not considered documents. They can only be opened
            // by passing them as arguments.
            Process.Start("IExplore.exe", "www.northwindtraders.com");

            // Start a Web page using a browser associated with .html and .asp files.
            Process.Start("IExplore.exe", "C:\\myPath\\myFile.htm");
            Process.Start("IExplore.exe", "C:\\myPath\\myFile.asp");
        }

        // Uses the ProcessStartInfo class to start new processes,
        // both in a minimized mode.
        void OpenWithStartInfo()
        {
            ProcessStartInfo startInfo = new ProcessStartInfo("IExplore.exe");
            startInfo.WindowStyle = ProcessWindowStyle.Minimized;

            Process.Start(startInfo);

            startInfo.Arguments = "www.northwindtraders.com";
        }

        static void Main()
        {
            // Get the path that stores favorite links.
            string myFavoritesPath =
                Environment.GetFolderPath(Environment.SpecialFolder.Favorites);

            MyProcess myProcess = new MyProcess();
            myProcess.OpenApplication(myFavoritesPath);
            myProcess.OpenWithArguments();
            myProcess.OpenWithStartInfo();
        }
    }
}
```

使用 GeneralUpdate.Core-2.1.0

```csharp
#region Launch1
args = new string[6] {
    "0.0.0.0",
    "1.1.1.1",
    "https://github.com/WELL-E",
    "http://192.168.50.225:7000/update.zip",
    @"E:\PlatformPath",
    "509f0ede227de4a662763a4abe3d8470",
};

GeneralUpdateBootstrap bootstrap = new GeneralUpdateBootstrap(); // 自动更新引导类
bootstrap.DownloadStatistics += OnDownloadStatistics; // 下载进度通知事件
bootstrap.ProgressChanged += OnProgressChanged; // 更新进度通知事件
bootstrap.Strategy<DefultStrategy>() // 注册策略，可自定义更新流程
    .Option(UpdateOption.Format, "zip") // 指定更新包格式，当前仅支持 zip
    .Option(UpdateOption.MainApp, "your application name") // 指定更新完成后启动的主程序名，无需加 .exe，仅名称
    .Option(UpdateOption.DownloadTimeOut, 60) // 下载超时（秒），未指定时默认 30 秒
    .RemoteAddress(args) // 使用前述参数数组
    .Launch(); // 启动更新
#endregion

#region Launch2

/*
 * Launch2
 * 新增第二种启动方式
 * 流程：
 * 1. 指定更新地址，如 https://api.com/GeneralUpdate?version=1.0.0.1，在 web API 中传入当前客户端版本
 * 2. 若需要更新，API 返回全部更新信息（详见 /Models/UpdateInfo.cs）
 * 3. 获取更新信息后，发起更新包的 HTTP 请求
 * 4. 下载
 * 5. 解压
 * 6. 更新本地文件
 * 7. 关闭更新程序
 * 8. 启动配置的主程序
 * 更新程序必须与主程序放在同一目录
 */

//GeneralUpdateBootstrap bootstrap2 = new GeneralUpdateBootstrap();
//bootstrap2.DownloadStatistics += OnDownloadStatistics;
//bootstrap2.ProgressChanged += OnProgressChanged;
//bootstrap2.Strategy<DefultStrategy>()
//    .Option(UpdateOption.Format, "zip")
//    .Option(UpdateOption.MainApp, "")
//    .Option(UpdateOption.DownloadTimeOut, 60) // 下载超时（秒），未指定时默认 30 秒
//    .RemoteAddress(@"https://api.com/GeneralUpdate?version=1.0.0.1") // 指定更新地址
//    .Launch();

#endregion

private static void OnProgressChanged(object sender, ProgressChangedEventArgs e)
{
    if (e.Type == ProgressType.Updatefile)
    {
        var str = $"Currently updating file: {e.ProgressValue}, total files to update: {e.TotalSize}";
        Console.WriteLine(str);
    }

    if (e.Type == ProgressType.Done)
    {
        Console.WriteLine("Update completed");
    }
}

private static void OnDownloadStatistics(object sender, DownloadStatisticsEventArgs e)
{
    Console.WriteLine($"Download speed: {e.Speed}, remaining time: {e.Remaining.Minute}:{e.Remaining.Second}");
}
```

使用 GeneralUpdate.Single-1.0.0

```csharp
/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App : Application, ISingleInstanceApp
{
    private const string AppId = "{7F280539-0814-4F9C-95BF-D2BB60023657}";

    [STAThread]
    protected override void OnStartup(StartupEventArgs e)
    {
        string[] resultArgs = null;

        if (e.Args == null || e.Args.Length == 0)
        {
            resultArgs = new string[6] {
                "0.0.0.0",
                "1.1.1.1",
                "https://github.com/WELL-E",
                "http://192.168.50.225:7000/update.zip",
                @"E:\PlatformPath",
                "509f0ede227de4a662763a4abe3d8470",
            };
        }
        else
        {
            resultArgs = e.Args;
        }

        if (resultArgs.Length != 6) return;
        if (SingleInstance<App>.InitializeAsFirstInstance(AppId))
        {
            var win = new MainWindow();
            var vm = new MainViewModel(resultArgs, win.Close);
            win.DataContext = vm;

            var application = new App();
            application.InitializeComponent();
            application.Run(win);
            SingleInstance<App>.Cleanup();
        }
    }

    public bool SignalExternalCommandLineArgs(IList<string> args)
    {
        if (this.MainWindow.WindowState == WindowState.Minimized)
        {
            this.MainWindow.WindowState = WindowState.Normal;
        }
        this.MainWindow.Activate();

        return true;
    }
}
```

常见问答

1. 存在多个版本迭代、需要跨版本更新时怎么办？

   只要不是框架级更新，就可以应用更新。无论跨多少次迭代或版本，只需将最终的包放到服务端即可。这里不涉及增量更新，因此如果更新内容很多，直接覆盖所有新文件即可。

2. GeneralUpdate 是否与客户端集成为一体？

   不是，GeneralUpdate 是独立于客户端的程序。

3. 它能进行增量更新、失败自动回滚，或更新本地数据或配置文件吗？

   目前不能。（该功能在开发计划中。）

4. GeneralUpdate 如何执行更新？

   更新方式为覆盖本地现有的客户端文件。

## 📍2020-05-03

1. 精简的启动代码如下：Launch1、Launch2

| 名称                   | 类型     | 说明                                             |
| ---------------------- | -------- | ------------------------------------------------ |
| UpdateOption.Format    | 配置参数 | 更新包的压缩格式（当前仅支持 zip）                |
| UpdateOption.MainApp   | 配置参数 | 更新完成后启动的主应用程序名称                    |
| DownloadStatistics     | 事件     | 更新包下载的事件通知                              |
| ProgressChanged        | 事件     | 更新进度的事件通知                                |
| Strategy()             | 方法     | 策略注入                                          |
| RemoteAddress()        | 方法     | 远程地址配置，无值时传入 args[]                   |
| Launch                 | 方法     | 启动更新                                          |
| GeneralUpdateBootstrap | 类       | 更新引导类                                        |

2. 新增 Strategy（更新策略），任何人都可以在不修改源码的情况下自由扩展更新方式，不限于默认更新策略。

3. 更新本地文件时会触发更新通知事件，明确指示待更新的文件总数与当前正在更新的文件。

4. 新增更新状态：Check（检查更新）、Download（下载更新包）、UpdateFile（更新文件）、Done（更新完成）、Fail（更新失败）。开发者可直接使用这组枚举值判断当前运行状态并做相应处理。

5. 新增对多个启动配置参数的校验。

```csharp
if (args != null)
{
    if (args.Length == 0)
    {
        throw new NullReferenceException("Args does not contain any elements.");
    }

    if (args.Length > elementNum)
    {
        throw new Exception($"The number of args cannot be greater than { elementNum }");
    }
}

if (string.IsNullOrWhiteSpace(PacketName))
{
    throw new NullReferenceException("packet name not set");
}

if (string.IsNullOrWhiteSpace(DownloadPath))
{
    throw new NullReferenceException("download path not set");
}

if (string.IsNullOrWhiteSpace(InstallPath))
{
    throw new NullReferenceException("install path not set");
}

if (string.IsNullOrWhiteSpace(MD5))
{
    throw new NullReferenceException("MD5 not set");
}
```

6. 下载更新进度通知事件将提供剩余下载时间（Remaining）与下载速度（Speed）。

```csharp
#region Launch1

args = new string[6] {
    "0.0.0.0",
    "1.1.1.1",
    "https://github.com/WELL-E",
    "http://192.168.50.225:7000/update.zip",
    @"E:\PlatformPath",
    "509f0ede227de4a662763a4abe3d8470",
};

GeneralUpdateBootstrap bootstrap = new GeneralUpdateBootstrap();
bootstrap.DownloadStatistics += OnDownloadStatistics;
bootstrap.ProgressChanged += OnProgressChanged;
bootstrap.Strategy<DefultStrategy>().
    Option(UpdateOption.Format, "zip"). // 指定更新包格式，当前仅支持 zip
    Option(UpdateOption.MainApp, "your application name"). // 指定更新完成后启动的主应用程序名，无需加 .exe，仅名称
    RemoteAddress(args). // 保留前述参数数组集合
    Launch();

#endregion

#region Launch2

/*
 * Launch2
 * 新增第二种启动方式
 * 流程：
 * 1. 指定更新地址，如 https://api.com/GeneralUpdate?version=1.0.0.1，在 web API 中传入当前客户端版本
 * 2. 若需要更新，API 返回全部更新信息（详见 /Models/UpdateInfo.cs）
 * 3. 获取更新信息后，发起更新包的 HTTP 请求
 * 4. 下载
 * 5. 解压
 * 6. 更新本地文件
 * 7. 关闭更新程序
 * 8. 启动配置的主程序
 * 更新程序必须与主程序放在同一目录
 */

// GeneralUpdateBootstrap bootstrap2 = new GeneralUpdateBootstrap();
// bootstrap2.DownloadStatistics += OnDownloadStatistics;
// bootstrap2.ProgressChanged += OnProgressChanged;
// bootstrap2.Strategy<DefultStrategy>().
//     .Option(UpdateOption.Format, "zip").
//     .Option(UpdateOption.MainApp, "KGS.CPP").
//     .RemoteAddress(@"https://api.com/GeneralUpdate?version=1.0.0.1"). // 指定更新地址
//     .Launch();

#endregion

private static void OnProgressChanged(object sender, ProgressChangedEventArgs e)
{
    if (e.Type == ProgressType.Updatefile)
    {
        var str = $"Currently updating file: {e.ProgressValue}, Total number of files to update: {e.TotalSize}";
        Console.WriteLine(str);
    }

    if (e.Type == ProgressType.Done)
    {
        Console.WriteLine("Update completed");
    }
}

private static void OnDownloadStatistics(object sender, DownloadStatisticsEventArgs e)
{
    Console.WriteLine($"Download speed: {e.Speed}, Remaining time: {e.Remaining.Minutes}:{e.Remaining.Seconds}");
}
```
