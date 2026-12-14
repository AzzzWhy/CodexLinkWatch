# Building and verifying the source

[简体中文](BUILD.md) · **English**

[Home](../README.en.md) · [Licenses and changes](../NOTICE.en.md) · [Test coverage](TESTING.en.md)

For routine use, download the [Windows x64 release](https://github.com/AzzzWhy/CodexLinkWatch/releases/tag/v1.3.0). For a source review or rebuild, start with a separate checkout and 64-bit PowerShell 7 on Windows. Read the scripts first. Keep build and test directories outside the repository and your personal Codex home. Commands below retain the actual Unicode file names in the repository.

## Build the panel

The monitor uses the Windows .NET Framework x64 C# compiler, Windows Forms, WMI and system SQLite. The tests use the Python 3.13 standard library. Run from the repository root.

```powershell
.\构建.ps1
python -X utf8 .\WSS\测试\test_monitor.py
python -X utf8 .\WSS\测试\test_language.py
```

The script compiles `源码\*.cs` into `CodexLinkWatch.exe` and `catalog\plugins\codex-link-watch\CodexLinkWatch.exe`. This step leaves plugin registration and the running client alone and requires no Rust download. The standalone panel can inspect official client logs. Full installation requires the engine described below.

The [language test](../WSS/测试/test_language.py) uses a temporary profile, simulated traffic and a hidden window. To save synthetic previews in both languages, pass `--screenshots D:\LinkWatchScreens` and choose a new directory outside the checkout.

The optional [plugin test](../WSS/测试/test_plugin.py) uses the installed official CLI under a temporary profile to add and remove a local marketplace and plugin. It checks the official executable hash first and requires a matching Store installation.

```powershell
$stock = Join-Path (Get-AppxPackage -Name OpenAI.Codex | Select-Object -First 1).InstallLocation 'app\resources\codex.exe'
python -X utf8 .\WSS\测试\test_plugin.py $stock
```

## Build the independent engine

This release uses [openai/codex rust-v0.177.4](https://github.com/openai/codex/tree/rust-v0.177.4). Plan for substantial disk space, RAM and network traffic. The initial toolchain, sources and dependencies can require hundreds of MB or more. The script installs an isolated Rust toolchain and executes dependency build scripts. Use an isolated, trusted environment. Keep the build directory private.

- Use Windows x64 with the Visual Studio 2022 x64 C++ tools, Windows SDK, CMake, Ninja, Python 3.13 and Git for Windows with OpenSSL. Tests look for `openssl.exe` in `mingw64\bin` or `usr\bin` under `C:\Program Files\Git`.
- The script downloads rustup from Rust’s official distribution, checks its published SHA-256 and installs `1.99.1-x86_64-pc-windows-msvc` under the build directory. Network access to Rust, GitHub archives and crates.io is required.
- Comparison tests require the matching signed official executable. Keep your current desktop version if it differs. You can still build and test the monitor alone.

Start a new PowerShell session. Substitute a short, empty path. The default is two compiler jobs. Add `-Jobs 1` if memory is limited or `-VSRoot` to specify a different installation. Close that shell afterward to discard its temporary environment.

```powershell
.\WSS\构建记录\从源码重建.ps1 -Destination D:\LinkWatchBuild
```

1. `prepare.py` downloads the tagged source, verifies the archive digest in [runtime.json](../WSS/runtime.json) and compares included upstream reference files.
2. `dependencies.py` checks repository names, commits and SHA-256 against the lockfile and [pinned Git sources](../WSS/构建记录/pinned-git-sources.json). Investigate any mismatch before changing expected values.
3. `prepare_cargo.py` and `prepare_deps.py` map pinned sources to local paths and adjust the workspace manifests and lockfile. `policy.py` and `wire_patch.py` apply the transport and metering changes and produce the two patches.
4. The build runs `cargo build --locked --release --bin codex -p codex-cli`. The distributed engine was built offline with cached dependencies and `--frozen`. The script records optimization, LTO, debug and code generation settings.
5. Local TLS, session recovery, frame accounting and cleartext rejection checks run without a live account. Most results are in `verified\测试结果.json` and the executable is `target\release\codex.exe`. Keep Python assertions enabled. Avoid `-O` and `PYTHONOPTIMIZE`.

Keep the build away from the user profile. The packaged installer pins a specific binary by SHA-256. A different compiler, path or link time can change a build digest. Byte-identical reproduction is not guaranteed.

## Pair a locally built engine with the panel

Review local build logs and test results first. Only use your own trusted build. A local report cannot authenticate an unknown executable. Open a fresh, non-administrator PowerShell session at the original checkout root.

```powershell
.\tools\Use-LocalBuild.ps1 -BuildDirectory D:\LinkWatchBuild
python -X utf8 .\WSS\测试\test_monitor.py --ledger-exe D:\LinkWatchBuild\CheckLedger.exe
python -X utf8 .\WSS\测试\verify_app_wire.py D:\LinkWatchBuild\target\release\codex.exe D:\LinkWatchBuild\CheckLedger.exe
.\安装引擎.ps1 -CheckOnly
```

`Use-LocalBuild.ps1` checks both patches, the official hash, version and local test report. It copies the local build to `WSS\codex.exe`, updates the custom digest in `WSS\runtime.json` and `源码\EngineFiles.cs` in this checkout, then runs `构建.ps1`. A different existing executable is left untouched. Official allowlisted hashes remain unchanged. The command leaves Codex closed if it was closed and performs no installation. Provide a new file name for `--ledger-exe`.

## Collect notices and source archives

In the build environment, run this command from `source\codex-rs`. Write UTF-8 output.

```powershell
cargo tree --frozen --target x86_64-pc-windows-msvc --package codex-cli --edges normal --prefix none --format '{p}|||{l}' |
    Out-File -FilePath D:\LinkWatchBuild\deps-tree.txt -Encoding utf8
```

Run the collector from the checkout root. `--mpl` specifies an external staging directory. The source archives stay out of Git.

```powershell
python -X utf8 .\tools\collect_notices.py D:\LinkWatchBuild D:\LinkWatchBuild\deps-tree.txt --mpl D:\LinkWatchBuild\mpl-archives
```

The collector writes `third-party\NOTICES.txt` and `third-party\MPL-SOURCES.md`. Preserve the corresponding component sources, licenses and change notices in any redistribution. Exclude test fixtures, login files, test certificates, databases, build caches and personal directories.
