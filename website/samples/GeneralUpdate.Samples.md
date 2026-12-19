---
sidebar_position: 12
---

# GeneralUpdate-Samples 示例中心

## 这是什么

GeneralUpdate-Samples 是一个基于 Avalonia 的跨平台桌面应用（Windows / Linux），把 GeneralLibrary 全家桶的核心能力收敛成 **30 个可直接运行的示例页**。它不是文档的替代品，而是"能跑起来的文档"：每个页面都直接调用组件的公开 API，你可以看着它执行——步骤时间线、实时日志、进度百分比、吞吐速度全部可见，还能一键查看该页面背后的源码。

:::info 第一次接触该从哪里开始
不需要先读任何组件文档。装好 [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)，克隆仓库，`dotnet run`，应用会自动生成演示素材并启动内嵌服务端，界面语言跟随操作系统（中文 / English 可随时切换）。从左侧导航第一项 **标准完整更新** 点 **运行**，跟着时间线看一遍，你就理解了一次完整更新在网络与文件系统层面发生了什么。
:::

仓库地址：[https://github.com/GeneralLibrary/GeneralUpdate-Samples](https://github.com/GeneralLibrary/GeneralUpdate-Samples)

## 它能给你什么帮助

| 你的处境 | 示例中心怎么帮你 |
| --- | --- |
| 想集成 GeneralUpdate 但不知道从哪下手 | 每个示例页就是一份**可运行的最小集成代码**。点「查看代码」看源码，「复制」后放进自己的项目改一改就能用 |
| 集成时行为和预期不符 | 对照示例页的步骤时间线与实时日志，逐阶段比对：版本校验 → 下载 → SHA256 → 解压 → 上报，哪一步差异一目了然 |
| 想确认库的边界行为 | 断点续传的 `Range/206`、镜像切换、哈希不一致拒收、驱动更新回滚、崩溃 dump 捕获……这些边角场景都有专门页面可复现 |
| 不敢在生产环境试危险操作 | Drivelution 页面对 `pnputil`/`dpkg` 做脚本化应答演练，Bowl 只监控自带测试子进程——**所有示例都不会改动你的系统** |
| 想搭建自己的更新服务端 | 内嵌 [SampleServer](https://github.com/GeneralLibrary/GeneralUpdate-Samples/tree/main/src/Server) 演示了完整的服务端契约（验证、上报、下载、SignalR 推送、OSS 清单），照着实现即可对接 |
| 要更新的程序不是 .NET 写的（Rust / Go / C++） | Native 分组用 Client + Upgrade 两个进程直接替换它们发布出来的 exe 和 dll，详见[用 Client + Upgrade 更新其他语言的程序](/samples/GeneralUpdate.Samples.Native) |

## 快速开始

### 从源码运行（推荐）

```sh
git clone https://github.com/GeneralLibrary/GeneralUpdate-Samples.git
cd GeneralUpdate-Samples
dotnet run
```

首次还原会使用仓库内 `src/feed` 随附的开发快照包（nuget.org 上尚无所需的 11.0 公开版本），因此不需要额外的 NuGet 配置，但首次还原需要网络。

### 首次启动会发生什么

- 应用在临时目录生成两版应用包、差分补丁、插件包、驱动包等演示素材，以及 Rust、Go、C++ 示例程序的更新包
- Kestrel 在 `127.0.0.1` 的**随机端口**启动内嵌服务端并自动上线（顶栏显示「服务端 · 运行中」）
- 界面语言跟随操作系统；顶栏可随时切换中英文，设置页提供跟随系统 / 明色 / 暗色主题
- 所有配置只保存在本地 `%LOCALAPPDATA%/GeneralUpdate-Samples/settings.json`

## 界面导览：示例页怎么看

![GeneralUpdate-Samples 示例中心：标准完整更新示例运行完成后的界面，左侧为步骤时间线，右侧为实时日志](/img/generalupdate-samples.webp)

每个示例页从上到下分四块，按顺序读就是一次完整的演练：

1. **页头**：组件名与最低库版本、标题、一句描述。右上角「查看代码」弹出该页的核心源码，右下角可**复制**或关闭——把代码抄进自己的项目是学习本仓库的推荐路径。Native 分组的页面还会启动其他进程，对话框左侧会列出这些进程的源码供切换。
2. **表单区**：服务端地址（仅需要服务端的页面）、版本参数、功能开关、场景选择（如 Drivelution 的八种更新结局）。表单控件上方的「运行 / 停止」按钮驱动整个示例。
3. **步骤时间线**：左侧面板按时间列出每个阶段，绿点表示已完成，当前阶段高亮；配合进度条与平均速度观察整体推进。
4. **实时日志 / 结果产物**：右侧面板默认显示带时间戳的逐行日志（可一键复制）；有产物的页面（如崩溃报告、备份清单、批量结果）可通过顶部开关切到结构化的结果视图。

:::tip 建议的阅读路径
先跑 **Core · 标准完整更新** 理解主流程；再开「校验下载文件的哈希」开关对比行为差异；然后按兴趣进入对应库的分组——做客户端更新看 Core 全部页面，做服务端对接看 SignalR 推送与 OSS 模式，关心异常恢复看备份回滚与 Drivelution 回滚场景。要更新的程序是 Rust、Go 或 C++ 写的，直接看 **Native** 分组。
:::

## 七个分组分别演示什么

| 分组 | 页面 | 你能学到 |
| --- | --- | --- |
| **Core · 应用更新** | 完整更新、断点续传、静默轮询、OSS 模式、SignalR 推送、备份回滚、事件订阅 | Client/Upgrade 双角色的标准更新流程；中断后续传；轮询静默更新；OSS 清单直连下载；SignalR 实时推送；版本备份与回滚；事件总线订阅 |
| **Differential · 差分** | 单文件差分、目录管线、补丁元数据、GUBUNDLE1 容器 | 用 bsdiff 生成与应用补丁；多文件目录级差分管线；读取补丁元数据做发布前校验；打包多补丁容器 |
| **Extension · 插件** | 插件生命周期、插件事件订阅 | 下载 → 哈希校验 → 激活 → 升级 → 回滚 → 卸载的完整插件生命周期；宿主与插件的事件互通 |
| **Bowl · 崩溃守护** | Normal 模式监控、Upgrade 自动回滚、DumpType 体积对比 | 接入崩溃监控捕获 dump 与报告；升级失败自动恢复文件；Full / Mini / Heap 三种 dump 的体积权衡。缺 ProcDump 时自动降级提示 |
| **GeneralZip · 归档压缩** | 压缩校验解压、格式对比、加密、安全浏览、归档维护、特殊格式 | 七种格式读写与性能对比；AES / SM4 / SM2 加密；zip 炸弹与非法路径防御；GBK 文件名、分卷等特殊格式处理 |
| **Drivelution · 驱动更新** | 驱动清单、包校验、镜像续传、更新流水线、批量更新与备份保留 | 驱动枚举与校验闸门；下载断点续传；八种更新结局（安装 / 演练 / 需重启 / 升级回滚 / 已最新 / 设备异常回滚 / 拒绝重试 / 超时）；并行批量与备份保留策略。全部为脚本化演练，不改系统 |
| **Native · Rust、Go、C++** | 更新 Rust 程序、更新 Go 程序、更新 C++ 程序 | 用 Client + Upgrade 两个进程替换非 .NET 程序的发布文件：单个 exe，或 exe 加 dll。程序自己启动升级器；Core 不会结束运行中的程序，由 Upgrade 的钩子等它退出。[专门页面](/samples/GeneralUpdate.Samples.Native) |

## 安全边界

- 内嵌服务端**只监听本机回环地址**，示例页的地址栏也只接受当前内嵌服务的回环地址与端口，不会向任意外部地址发起更新
- 每次运行使用独立的临时目录，运行结束自动清理；Core 的事件总线是进程级的，因此示例串行执行，避免互相干扰
- Drivelution 的安装、回滚、超时等场景通过脚本化 `ICommandRunner` 应答，`pnputil` / `dpkg` 的调用只记录参数、不真正执行
- Bowl 只启动随应用发布的测试子进程 `Bowl.TestPeer`，缺 ProcDump 时显示降级警告而不失败
- Native 页面启动的示例程序（Rust / Go / C++）和升级器的两个进程都来自临时目录，升级地址只指向内嵌服务端；运行、停止或失败时都会一并结束并删除

## 常见问题

- **运行按钮是灰的？** 该示例需要服务端但服务端已停止——到「服务端」页点「启动」即可；地址栏不允许修改为外部地址是刻意的安全设计。
- **想跑真实驱动安装？** 示例中心刻意不提供。真实安装需要管理员权限与签名驱动包，Drivelution 页面用脚本化演练展示同样的代码路径，详见 [Drivelution 组件文档](/docs/doc/GeneralUpdate.Drivelution)。
- **Bowl 页面提示缺工具？** 按[英文 README 的 Setup 一节](https://github.com/GeneralLibrary/GeneralUpdate-Samples#bowl-crash-guard)将 ProcDump 放入运行目录的 `Applications\Windows`，重启应用后自动识别。
- **想看某个示例的完整源码？** 页内「查看代码」显示的是该页核心类；完整工程在仓库 `src/Center/Samples` 下按库分目录组织。
- **Native 页面提示缺少发布文件？** 仓库自带 `src/native/published` 下三种语言、两个版本的发布文件；如果被删掉了，运行一次 `src/native/build.ps1` 或 `build.sh` 即可重新生成。

## 相关资源

- [用 Client + Upgrade 更新其他语言的程序](/samples/GeneralUpdate.Samples.Native)
- [GeneralUpdate 组件文档](/docs/doc/Component%20Introduction)
- [GeneralZip 文档](/zip/doc/GeneralZip)
- [Bowl 文档](/bowl/doc/Bowl)
- [GeneralUpdate.Tools 文档](/tools/quickstart/GeneralUpdate.PacketTool)
- [GeneralUpdate 仓库](https://github.com/GeneralLibrary/GeneralUpdate)
