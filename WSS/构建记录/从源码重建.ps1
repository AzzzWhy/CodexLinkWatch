# Requires Python 3.13, VS 2022 C++ x64, CMake, Ninja and an Internet connection.
# This is an optional source build. Running the distributed EXE does not require any downloads.
[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$Destination,
      [ValidateRange(1,24)][int]$Jobs=2,
      [string]$VSRoot='C:\Program Files\Microsoft Visual Studio\2022\Community')
$ErrorActionPreference='Stop'
$buildRoot=[IO.Path]::GetFullPath($Destination)
if((Test-Path -LiteralPath $buildRoot) -and (Get-ChildItem -LiteralPath $buildRoot -Force|Select-Object -First 1)){throw '请选择空目录。 / Choose an empty directory.'}
[void][IO.Directory]::CreateDirectory($buildRoot)
$env:WSSBUILD=$buildRoot
$env:WSSSRC=Join-Path $buildRoot 'verified'
[void][IO.Directory]::CreateDirectory($env:WSSSRC)
$env:RUSTUP_HOME=Join-Path $buildRoot 'rustup'
$env:CARGO_HOME=Join-Path $buildRoot 'cargo'
$env:RUSTUP_TOOLCHAIN='1.99.1-x86_64-pc-windows-msvc'
$env:PATH="$env:CARGO_HOME\bin;$env:PATH"
$env:CARGO_TARGET_DIR=Join-Path $buildRoot 'target'
$env:CARGO_NET_RETRY='3'
$env:CARGO_HTTP_TIMEOUT='100'
$env:CARGO_TERM_COLOR='never'
$env:CARGO_INCREMENTAL='0'
$env:PROJECT=Join-Path $buildRoot 'source'
$env:VSROOT=$VSRoot
$env:VSCMD_SKIP_SENDTELEMETRY='1'
$env:PYTHONUTF8='1'
$env:PYTHONUNBUFFERED='1'
$env:RUSTUP_NO_UPDATE_CHECK='1'
$env:WSSCOD=Join-Path (Get-AppxPackage -Name OpenAI.Codex |Select-Object -First 1).InstallLocation 'app\resources\codex.exe'
$base=Split-Path -Parent $PSScriptRoot
$ref=Get-Content -LiteralPath (Join-Path $base 'runtime.json') -Raw -Encoding UTF8|ConvertFrom-Json
if ($env:PYTHONOPTIMIZE) { throw '请关闭 Python 优化模式以运行全部测试断言。 / Use Python without optimization so that test assertions run.' }
if (!(Test-Path -LiteralPath (Join-Path $VSRoot 'VC\Auxiliary\Build\vcvars64.bat'))) { throw '请通过 -VSRoot 指定 VS 2022 的安装目录。 / Use -VSRoot to specify the Visual Studio 2022 directory.' }
if ((Get-FileHash -Algorithm SHA256 -LiteralPath $env:WSSCOD).Hash -ne $ref.officialSha256 -or
    (Get-AuthenticodeSignature -LiteralPath $env:WSSCOD).Status -ne 'Valid') {
    throw '对照测试依赖匹配的官方版本，当前官方引擎与记录不符。 / Reference tests require the matching official engine.'
}
foreach($f in 'Cargo.lock','pinned-git-sources.json','workspace.toml','client.rs','retry.rs','prepare.py','dependencies.py','policy.py','prepare_cargo.py','prepare_deps.py','suite.py','wire_patch.py'){
 Copy-Item -LiteralPath (Join-Path $PSScriptRoot $f) -Destination $buildRoot
}
foreach($f in 'local_wss_tests.py','appserver_tests.py','migration_test.py','verify_wire.py','verify_app_wire.py','test_ws_scheme.py'){Copy-Item -LiteralPath (Join-Path $base ('测试\'+$f)) -Destination $buildRoot}
Set-Location -LiteralPath $buildRoot
foreach($f in 'prepare.py','dependencies.py','prepare_cargo.py','prepare_deps.py','policy.py','wire_patch.py'){
 python -X utf8 $f
 if($LASTEXITCODE){throw "构建准备失败 / Build preparation failed $f"}
 if($f -eq 'prepare.py' -and (Get-FileHash -LiteralPath '.\openai-codex-0.177.4.tar.gz').Hash -ne $ref.sourceTarSha256){throw '来源归档与打包时不一致，已停止。 / The source archive has changed. Build stopped.'}
}

$vcvars=Join-Path $env:VSROOT 'VC\Auxiliary\Build\vcvars64.bat'
$env:LWVC=$vcvars
$lines=& "$env:windir\System32\cmd.exe" /d /c 'call "%LWVC%" >nul && set'
if($LASTEXITCODE){throw 'vs build environment / 找不到 Visual Studio 构建环境'}
foreach ($l in $lines){$kv=$l -split '=',2;if($kv.Length -eq 2 -and $kv[0] -match '^(path|include|lib|libpath|vcinstall.*|vctools.*|vscmd.*|vsinstall.*|windowssdk.*|windowssdkdir.*|framework.*|extension.*|universalcrt.*|ucrt.*|devEnvDir|visualstudio.*|netfxsdkdir)$'){ [Environment]::SetEnvironmentVariable([string]$kv[0],[string]$kv[1],'Process') }}
$env:PATH="$env:CARGO_HOME\bin;$buildRoot\tools\bin;$env:PATH"
$env:GIT_TERMINAL_PROMPT='0'
$env:GCM_INTERACTIVE='Never'
$env:CARGO_HTTP_MULTIPLEXING='true'
$env:CARGO_NET_RETRY='3'
$env:CMAKE_GENERATOR='Ninja'
$env:CMAKE_BUILD_PARALLEL_LEVEL=[string][Math]::Min($Jobs,4)
$env:CARGO_TARGET_X86_64_PC_WINDOWS_MSVC_LINKER=(Get-Command link.exe).Source
Set-Location -LiteralPath "$env:PROJECT\codex-rs"

$env:CARGO_PROFILE_RELEASE_LTO='off'
$env:CARGO_PROFILE_RELEASE_DEBUG='0'
$env:CARGO_PROFILE_RELEASE_STRIP='symbols'
$env:CARGO_PROFILE_RELEASE_CODEGEN_UNITS='64'
$env:CARGO_PROFILE_RELEASE_OPT_LEVEL='2'
$env:CARGO_PROFILE_RELEASE_INCREMENTAL='false'
$env:CARGO_PROFILE_RELEASE_BUILD_OVERRIDE_DEBUG='0'
$env:CARGO_PROFILE_RELEASE_BUILD_OVERRIDE_OPT_LEVEL='0'
$env:CARGO_PROFILE_RELEASE_BUILD_OVERRIDE_CODEGEN_UNITS='128'
$env:CARGO_NET_OFFLINE='false'
$env:CARGO_BUILD_JOBS=[string]$Jobs

& "$env:CARGO_HOME\bin\cargo.exe" build --locked --release --bin codex -p codex-cli
if($LASTEXITCODE){throw '编译失败 / Build failed'}
Set-Location -LiteralPath $buildRoot
python -X utf8 .\suite.py "$env:CARGO_TARGET_DIR\release\codex.exe"
if($LASTEXITCODE){throw '测试未通过 / Tests failed'}
python -X utf8 .\verify_wire.py "$env:CARGO_TARGET_DIR\release\codex.exe"
if($LASTEXITCODE){throw 'WSS 帧计量测试未通过 / WSS accounting test failed.'}
python -X utf8 .\test_ws_scheme.py "$env:CARGO_TARGET_DIR\release\codex.exe"
if($LASTEXITCODE){throw '明文 WebSocket 拒绝测试未通过 / Cleartext WebSocket rejection test failed.'}
Write-Host '已验证独立程序，未改变原客户端。 / Independent engine verified. The original client is unchanged.' "$env:CARGO_TARGET_DIR\release\codex.exe"
