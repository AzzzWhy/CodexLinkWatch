# Pin only a locally built engine in a source checkout. Never modifies the installed runtime.
[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$BuildDirectory)
$ErrorActionPreference = 'Stop'
$rootDir = Split-Path -Parent $PSScriptRoot
$engine = Join-Path $BuildDirectory 'target\release\codex.exe'
$verified = Join-Path $BuildDirectory 'verified'
$report = Get-Content -Raw -Encoding UTF8 -LiteralPath (Join-Path $verified '测试结果.json') | ConvertFrom-Json
$runtime = Join-Path $rootDir 'WSS\runtime.json'
$source = Join-Path $rootDir '源码\EngineFiles.cs'
$dest = Join-Path $rootDir 'WSS\codex.exe'
$manifest = [IO.File]::ReadAllText($runtime)
$code = [IO.File]::ReadAllText($source)
$info = $manifest | ConvertFrom-Json
$old = $info.hashes.'codex.exe'
$hash = (Get-FileHash -LiteralPath $engine -Algorithm SHA256).Hash
if (Test-Path -LiteralPath (Join-Path $rootDir 'MANIFEST.sha256')) {
    throw '请在单独的源码副本中操作，保留发行包。 / Use a separate source checkout to preserve the release package.'
}
if (!$report.ok -or $report.engineSha256 -ne $hash -or $report.officialSha256 -ne $info.officialSha256 -or
    $report.version -ne $info.version -or $info.version -ne '0.177.4') {
    throw '引擎或原版与本地测试报告不匹配。请核对来源并重跑构建测试。 / Engine or stock binary differs from the test report. Check sources and rerun the tests.'
}
foreach ($name in @('codex-0.177.4-wss-only.patch','linkwatch-wire.patch')) {
    $expected = (Get-FileHash -Algorithm SHA256 -LiteralPath (Join-Path $rootDir ('WSS\'+$name))).Hash
    if ((Get-FileHash -Algorithm SHA256 -LiteralPath (Join-Path $verified $name)).Hash -ne $expected) {
        throw "本地构建使用的补丁与仓库不匹配。 / Build patch differs from the repository $name"
    }
}
if ($old -cnotmatch '^[A-F0-9]{64}$' -or ([regex]::Matches($code, $old)).Count -ne 1 -or
    ([regex]::Matches($manifest, $old)).Count -ne 1) { throw '旧哈希不唯一或格式错误。 / Invalid or ambiguous previous hash.' }
if (!(Test-Path -LiteralPath $dest)) { Copy-Item -LiteralPath $engine -Destination $dest }
if ((Get-FileHash -LiteralPath $dest -Algorithm SHA256).Hash -ne $hash) {
    throw '已有另一个 WSS\codex.exe，未覆盖。请使用干净的源码目录。 / Another engine is already present. Use a clean checkout.'
}
$encoding = [Text.UTF8Encoding]::new($false)
[IO.File]::WriteAllText($source, $code.Replace($old,$hash), $encoding)
[IO.File]::WriteAllText($runtime, $manifest.Replace($old,$hash), $encoding)
& (Join-Path $rootDir '构建.ps1')
Write-Host "已用本地验证过的引擎重新编译卫士。未运行安装。 / Rebuilt LinkWatch with your verified engine. No installation performed.SHA-256 $hash"
