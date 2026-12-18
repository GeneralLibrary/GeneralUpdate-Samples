---
sidebar_position: 13
---

# 用 Client + Upgrade 更新其他语言的程序

## 这是什么

GeneralUpdate 的 **Client** 和 **Upgrade** 本来就是两个独立的进程：Client 负责校验版本、下载更新包，Upgrade 负责替换文件、写回版本并重新启动主程序。对它们来说，“主程序”只是清单里的一个文件名，不要求是 .NET 应用。所以可以原样拿来更新 **Rust、Go、C++** 程序的发布文件——单个 exe，或者 exe 加 dll，和更新一个 C# 程序发布出来的 exe 与 dll 没有任何区别。

示例中心的 **Native · Rust、Go、C++** 分组有三页：更新 Rust 程序、更新 Go 程序、更新 C++ 程序。每一页都会在临时目录里部署一份 1.0.0.0 的程序、`generalupdate.manifest.json` 和 `update/` 目录下的升级器，然后由**程序自己**启动升级器，看着它被替换成 2.0.0.0 并重新运行起来。

![GeneralUpdate-Samples 示例中心：更新 Rust 程序执行完成后的界面，左侧导航底部是 Native 分组，中间时间线列出了从部署到比对的每个步骤，右侧是程序、Client、Upgrade 和 Core 的实时日志](/img/generalupdate-samples-native.webp)

程序本身不依赖 .NET，也不链接任何 GeneralUpdate 的库；依赖 .NET 的只有随它分发的两个升级器进程。

## 一次更新里发生了什么

| 阶段 | 进程 | 做了什么 |
| --- | --- | --- |
| 1 | 你的程序（Rust / Go / C++） | 在合适的时机启动 `update/Client`，不等待它，自己继续运行 |
| 2 | Client | 用环境变量里的地址向服务端校验版本 → 下载更新包 → 通过 Core 的加密 IPC 文件交接 → 启动 `update/Upgrade`，然后自己退出 |
| 3 | Upgrade | 等待你的程序退出 → 校验 SHA256 → 解压覆盖安装目录 → 把新版本写回清单 → 重新启动你的程序 |

升级器使用的是和 .NET 应用完全相同的 Core 流程（[执行流程文档](https://github.com/GeneralLibrary/GeneralUpdate/blob/master/docs/core-execution-flow.md)），示例服务端只返回主程序的更新包，所以日志里是 `Scenario=MainOnly`。Core 同样支持一并更新升级器自身（`UpgradeOnly`、`Both`），由服务端返回哪些包决定。

## 安装目录长什么样

```text
my-app/                            安装目录（示例里是一个临时目录）
├── my-app.exe                     Rust、Go：发布出来就是一个文件
│   my-app-core.dll                C++：exe 加 dll，两个都会被替换
├── generalupdate.manifest.json
└── update/                        清单里的 updatePath：随程序一起分发的升级器
    ├── Client.exe                 你的程序启动它
    ├── Upgrade.exe                Client 启动它
    ├── GeneralUpdate.Core.dll     两个进程共同依赖的库
    └── …                          其余依赖文件
```

## 接入只有一处

程序里只需要启动 `update/Client`。三种语言的示例各用了自己最普通的“启动一个进程”：

```rust
// Rust：src/native/rust/src/main.rs
let client = dir.join("update").join(if cfg!(windows) { "Client.exe" } else { "Client" });
std::process::Command::new(client).spawn()?;
```

```go
// Go：src/native/go/main.go
command := exec.Command(filepath.Join(dir, "update", updaterName))
command.Stdout, command.Stderr = os.Stdout, os.Stderr
command.Start()
```

```cpp
// C++：src/native/cpp/main.cpp
CreateProcessW(client.c_str(), nullptr, nullptr, nullptr, TRUE, CREATE_NO_WINDOW, nullptr, nullptr, &startup, &process);
```

服务端地址通过环境变量传给整棵进程树，Client 和 Upgrade 都会读取；也可以在启动 Client 时直接传 `--url`、`--report`、`--key` 和 `--install`。

| 变量 | 含义 |
| --- | --- |
| `GENERALUPDATE_UPDATEURL` | 版本校验接口，例如 `https://host/Upgrade/Verification` |
| `GENERALUPDATE_REPORTURL` | 状态上报接口，例如 `https://host/Upgrade/Report` |
| `GENERALUPDATE_APPKEY` | 服务端分配的 AppKey |

其余信息写在程序旁边的 `generalupdate.manifest.json` 里：

```json
{
  "mainAppName": "rust-app.exe",
  "updateAppName": "Upgrade.exe",
  "updatePath": "update",
  "clientVersion": "1.0.0.0",
  "productId": "rust"
}
```

服务端按请求里的 `productId` 返回这个程序的更新包。更新包就是一个 zip，解压后的目录结构就是安装目录的结构——示例的 C++ 包里是 `cpp-app.exe` 和 `cpp-core.dll`。

## 谁来结束正在运行的程序

这是和 .NET 应用唯一不同的地方。.NET 宿主把更新交给升级器之后会自行退出，所以 Core 从不负责结束主程序。原生程序不会自己退出，在 Windows 上运行中的 exe 和 dll 还被系统锁着，Upgrade 必须等它结束。

示例的 Upgrade 注册了一个 `IUpdateHooks` 钩子（`src/Updater/Upgrade/MainProgramHooks.cs`），在替换文件之前：

1. 在安装目录创建 `generalupdate.stop`；
2. 最多等 5 秒，让程序看到文件后自行退出（示例程序每 100 ms 检查一次）；
3. 还有残留，就先发关闭消息，再结束进程；
4. 返回 `true`，Core 的流水线继续：校验 → 解压 → 写回版本 → 启动新版本。

```csharp
public async Task<bool> OnBeforeUpdateAsync(HookContext ctx)
{
    var program = MainProgram.Locate(ctx.InstallPath);
    var running = MainProgram.Find(program);
    await File.WriteAllTextAsync(Path.Combine(ctx.InstallPath, StopFile), string.Empty);
    // …等待退出，超时后 GracefulExit.ShutdownAsync(process, timeout)…
    return true;
}
```

在你的程序里，把“检查 `generalupdate.stop`”换成你自己的退出机制即可，例如命名管道、信号或本地端口。页面上关掉「程序收到通知后自行退出」开关，程序就会忽略这个文件，可以看到兜底路径：宽限期之后进程被结束，更新照样完成。

## 页面上看到的是什么

- **步骤时间线**：部署 → 查看发布文件 → 启动程序 → Client 发现新版本 → 下载 → 启动 Upgrade → 通知退出 → 程序已退出（退出码、主动或强制、耗时）→ 校验哈希 → 解压 → 新版本已替换 → 拉起新版本 → 与发布文件逐个比对 → 停止
- **实时日志**：程序自身的输出、`## client` / `## upgrade` 标记，以及 Core 在两个升级器进程里打的跟踪信息，按到达顺序排列
- **查看代码**：示例的编排代码、该语言的程序源码、升级器 Client 与 Upgrade 的源码，在左侧列表里切换

![查看代码对话框：左侧列出示例代码、Rust 程序的 main.rs 和升级器的五个源文件，右侧显示选中的 main.rs](/img/generalupdate-samples-native-code.webp)

运行结束后，示例会逐文件比对安装目录与 2.0.0.0 发布文件的 SHA256，检查清单里的版本、`--version` 的输出和服务端收到的成功上报，然后停止新版本并清理目录。

## 用到自己的项目里

1. 新建两个很小的可执行程序（示例的 [src/Updater](https://github.com/GeneralLibrary/GeneralUpdate-Samples/tree/main/src/Updater) 可以直接改造）：Client 用 `AppType.Client` 调用 `GeneralUpdateBootstrap`，Upgrade 用 `AppType.Upgrade` 并通过 `Hooks<T>()` 注册等待主程序退出的钩子。
2. 发布时把两个程序的构建产物放进程序目录下的 `update/`，并写好 `generalupdate.manifest.json`。
3. 程序在合适的时机启动 `update/Client`，并实现自己的退出机制。
4. 服务端按 `productId` 返回更新包，包内是相对于安装目录的文件布局。

目标机器需要 .NET 运行时来跑这两个升级器（示例是框架依赖发布，需要 .NET 10 运行时；也可以改成自包含发布，体积会大一些）。**被更新的程序不需要。**

## 示例程序是怎么来的

[src/native](https://github.com/GeneralLibrary/GeneralUpdate-Samples/tree/main/src/native) 下是三种语言的源码，[build.ps1](https://github.com/GeneralLibrary/GeneralUpdate-Samples/blob/main/src/native/build.ps1) 和 [build.sh](https://github.com/GeneralLibrary/GeneralUpdate-Samples/blob/main/src/native/build.sh) 分别在 Windows 和 Linux 上把每个程序编译成 1.0.0.0 和 2.0.0.0 两个版本，输出到 `src/native/published/<rid>/<语言>/<版本>/`。仓库里已经带了 `win-x64` 和 `linux-x64` 的产物，运行示例不需要安装这些工具链；只有修改了源码才需要重新构建（cargo、Go、以及作为 C++ 编译器的 zig）。

## 相关资源

- [GeneralUpdate-Samples 示例中心](/samples/GeneralUpdate.Samples)
- [Core 执行流程文档](https://github.com/GeneralLibrary/GeneralUpdate/blob/master/docs/core-execution-flow.md)
- [GeneralUpdate 组件文档](/docs/doc/Component%20Introduction)
