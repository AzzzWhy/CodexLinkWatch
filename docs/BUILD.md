# 从源码构建和复核

**简体中文** · [English](BUILD.en.md)

[返回首页](../README.md) · [许可和改动](../NOTICE.md) · [测试范围](TESTING.md)

正常使用可直接下载 [Windows x64 发行包](https://github.com/AzzzWhy/CodexLinkWatch/releases/tag/v1.3.0)。下面步骤用于审阅代码或在自己的环境中重建。请使用独立源码目录和 Windows 上的 64 位 PowerShell 7，先阅读脚本。构建输出与测试临时目录请放在仓库和个人 Codex 目录之外。

## 构建流量卫士

依赖 Windows 自带的 .NET Framework 64 位 C# 编译器、WinForms、WMI 和系统 SQLite。自动测试使用 Python 3.13 标准库。在仓库根目录执行以下命令。

```powershell
.\构建.ps1
python -X utf8 .\WSS\测试\test_monitor.py
python -X utf8 .\WSS\测试\test_language.py
```

脚本编译 `源码\*.cs`，生成根目录的 `CodexLinkWatch.exe` 和 `catalog\plugins\codex-link-watch\CodexLinkWatch.exe`。这一步不安装插件、重启客户端或下载 Rust。仅编译面板可以观察官方客户端日志。完整的专用引擎和安装功能还需要下面的构建结果。

[界面测试](../WSS/测试/test_language.py)使用独立临时目录、合成流量和隐藏窗口。可加 `--screenshots D:\LinkWatchScreens` 将中英文界面样图写到一个尚不存在的新目录，目录应位于仓库之外。

可选的插件注册测试会在临时目录调用已安装的官方 CLI，校验插件清单和添加、移除命令。测试先核对官方引擎哈希，要求本版匹配的商店安装。

```powershell
$stock = Join-Path (Get-AppxPackage -Name OpenAI.Codex | Select-Object -First 1).InstallLocation 'app\resources\codex.exe'
python -X utf8 .\WSS\测试\test_plugin.py $stock
```

## 构建独立引擎

本版基于 [openai/codex rust-v0.177.4](https://github.com/openai/codex/tree/rust-v0.177.4)。重建需要较多磁盘、内存和网络流量，首次下载工具链、源码和依赖可能耗费数百 MB 或更多。脚本会在新目录中安装独立 Rust 工具链，并执行依赖的构建脚本。请仅在可信、独立的环境使用，勿上传整个构建目录。

需要准备以下环境。

- Windows x64，Visual Studio 2022 的 C++ x64 工具链和 Windows SDK，CMake、Ninja、Python 3.13、Git for Windows 及其 OpenSSL。测试脚本在 `C:\Program Files\Git` 的 `mingw64\bin` 或 `usr\bin` 查找 `openssl.exe`。
- Rust `1.99.1-x86_64-pc-windows-msvc`，脚本通过 Rust 官方分发源下载 rustup、核对发布的 SHA-256，再安装到构建目录。联网环境需要能访问 Rust、GitHub 源码归档和 crates.io。
- 本版的对照测试需要已安装匹配且签名有效的官方引擎。请不要为了测试降级现有桌面程序。若版本不符，仍可编译和测试上面的监测面板。

在一个新 PowerShell 窗口里运行。默认使用 2 个并行编译任务，内存紧张时加 `-Jobs 1`。结束后可直接关闭该窗口，避免临时构建变量影响其他工作。示例中的路径应改为本机的短路径空目录。Visual Studio 的安装位置不同，可以加 `-VSRoot` 指向对应版本目录。

```powershell
.\WSS\构建记录\从源码重建.ps1 -Destination D:\LinkWatchBuild
```

脚本会执行以下步骤。

1. `prepare.py` 下载标签源码，核对 [runtime.json](../WSS/runtime.json) 中对应的归档哈希，并与仓库提供的上游原始文件比较。
2. `dependencies.py` 按锁文件和 [Git 来源清单](../WSS/构建记录/pinned-git-sources.json) 检查仓库名、提交和归档 SHA-256。归档发生变化会停止。先查清原因，不要直接替换预期哈希。
3. `prepare_cargo.py` 与 `prepare_deps.py` 将固定的 Git 依赖映射到构建目录，调整工作区清单和锁文件。`policy.py` 与 `wire_patch.py` 分别应用连接和帧计量修改，生成两份差异。
4. 使用 `cargo build --locked --release --bin codex -p codex-cli` 构建。随本版发布的引擎使用本机已缓存的依赖，以 `--frozen` 离线编译。构建脚本记录了优化等级、LTO、调试信息和代码生成设置。
5. 先执行本地 TLS 和会话恢复对照测试，再核对帧收发字节和明文连接拒绝行为。主要结果在 `verified\测试结果.json`，引擎位于 `target\release\codex.exe`。这些测试不需要真实账号。请勿启用 Python 的 `-O` 或 `PYTHONOPTIMIZE`。

不要在用户配置目录中运行构建脚本。安装包通过 SHA-256 绑定确切的引擎文件。编译器、路径和链接时间等差异可能改变产物哈希，不承诺逐字节可复现。

## 用本地引擎配套编译面板

在一个新的普通 PowerShell 窗口里回到独立源码目录。先审阅构建日志和测试结果，确认本地引擎来自自己的可信构建。仅凭本地报告不能认证陌生来源的程序。

```powershell
.\tools\Use-LocalBuild.ps1 -BuildDirectory D:\LinkWatchBuild
python -X utf8 .\WSS\测试\test_monitor.py --ledger-exe D:\LinkWatchBuild\CheckLedger.exe
python -X utf8 .\WSS\测试\verify_app_wire.py D:\LinkWatchBuild\target\release\codex.exe D:\LinkWatchBuild\CheckLedger.exe
.\安装引擎.ps1 -CheckOnly
```

`Use-LocalBuild.ps1` 核对两份补丁、原版哈希、版本和本地测试报告，将本地引擎复制到 `WSS\codex.exe`，只更新工作副本的 `WSS\runtime.json` 与 `源码\EngineFiles.cs` 中专用引擎的哈希，再执行 `构建.ps1`。现有不同的 EXE 不会被覆盖。该操作不改变官方文件哈希白名单，也不会安装或启动客户端。`--ledger-exe` 请使用尚不存在的输出文件名。

## 依赖清单

若需核对依赖，在上面的构建环境中，从 `source\codex-rs` 运行以下命令。使用 UTF-8 写入文本。随后从本仓库根目录运行收集脚本。`--mpl` 指定的是发行包暂存目录，源码归档不会进入 Git。

```powershell
cargo tree --frozen --target x86_64-pc-windows-msvc --package codex-cli --edges normal --prefix none --format '{p}|||{l}' |
    Out-File -FilePath D:\LinkWatchBuild\deps-tree.txt -Encoding utf8
```

```powershell
python -X utf8 .\tools\collect_notices.py D:\LinkWatchBuild D:\LinkWatchBuild\deps-tree.txt --mpl D:\LinkWatchBuild\mpl-archives
```

脚本生成 `third-party\NOTICES.txt` 和 `third-party\MPL-SOURCES.md`。若二次发布，请同时提供匹配的组件源码、许可和变更说明。不要把 `fixture`、登录文件、测试证书、数据库、构建缓存或私人目录加入分发包。
