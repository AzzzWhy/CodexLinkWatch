# Read-only preflight for an extracted release. Does not launch or install Codex.
[CmdletBinding()]
param([switch]$OnlyFiles)
$ErrorActionPreference = 'Stop'
$manifest = Join-Path $PSScriptRoot 'MANIFEST.sha256'
if (!(Test-Path -LiteralPath $manifest -PathType Leaf)) {
    throw '找不到 MANIFEST.sha256。请完整解压 Releases 里的 Windows 运行包。源码包不含此清单。 / MANIFEST.sha256 is missing. Extract the complete Windows release. The source archive has no manifest.'
}
$rootDir = [IO.Path]::GetFullPath($PSScriptRoot).TrimEnd('\') + '\'
$files = @{}
foreach ($line in [IO.File]::ReadAllLines($manifest, [Text.Encoding]::UTF8)) {
    if ($line -notmatch '^([a-fA-F0-9]{64})  ([^:]+)$') { throw '清单格式异常。 / Invalid manifest format.' }
    $digest = $Matches[1]
    $name = $Matches[2]
    if ([IO.Path]::IsPathRooted($name) -or $name.Contains('\') -or $name.Split('/') -contains '..') {
        throw '清单包含异常路径。 / Invalid path in the manifest.'
    }
    $file = [IO.Path]::GetFullPath((Join-Path $rootDir $name))
    if (!$file.StartsWith($rootDir, [StringComparison]::OrdinalIgnoreCase) -or $files.ContainsKey($name)) {
        throw '清单路径重复或超出解压目录。 / Duplicate path or file outside the package.'
    }
    if (!(Test-Path -LiteralPath $file -PathType Leaf) -or
        (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -ne $digest) {
        throw "校验失败。文件可能缺失或发生变化，停止安装。 / Verification failed. Do not install. Missing or changed file $name"
    }
    $files[$name] = $digest
}
foreach ($n in @('Verify.ps1','Restore-Official.ps1','Install.ps1','Uninstall.ps1','预检.ps1',
    'CodexLinkWatch.exe','WSS/codex.exe','WSS/runtime.json','安装.ps1','安装引擎.ps1',
    '卸载.ps1','下次使用官方原版.ps1','catalog/plugins/codex-link-watch/CodexLinkWatch.exe',
    'catalog/plugins/codex-link-watch/mcp.json','catalog/plugins/codex-link-watch/plugin.json')) {
    if (!$files.ContainsKey($n)) { throw "关键文件未列在清单里。 / Required file missing from the manifest $n" }
}
if ($files['CodexLinkWatch.exe'] -ne $files['catalog/plugins/codex-link-watch/CodexLinkWatch.exe']) {
    throw '插件与面板的可执行文件不一致。 / Plugin and panel executables differ.'
}
Write-Host "清单内的 $($files.Count) 个文件校验通过。核对清单不能代替确认下载来源。 / Verified $($files.Count) files. Check the download source separately."
if ($OnlyFiles) { return }
if (![Environment]::Is64BitProcess -or $env:PROCESSOR_ARCHITECTURE -ne 'AMD64') {
    throw '需要 Windows x64 及 64 位 PowerShell。 / Requires Windows x64 and 64-bit PowerShell.'
}
if ($env:CODEX_APP_SERVER_WS_URL) {
    throw '检测到自定义 app-server。当前专用版不支持此启动方式。 / The WSS-only engine does not support a custom app-server.'
}
& (Join-Path $PSScriptRoot '安装引擎.ps1') -CheckOnly
Write-Host '预检结束。本次没有安装插件、写入偏好或重启 Codex。 / Preflight complete. No plugin installed, preference written or Codex restart requested.'
