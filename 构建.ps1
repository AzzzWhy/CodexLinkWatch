$ErrorActionPreference='Stop'
$watchRoot=$PSScriptRoot
$guard=Join-Path $watchRoot 'CodexLinkWatch.exe'
$srcGuard=Join-Path $watchRoot '源码'
$csc=Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$files=@(Get-ChildItem -LiteralPath $srcGuard -Filter '*.cs' |ForEach-Object FullName)
& $csc /utf8output /nologo /codepage:65001 /optimize+ /platform:x64 /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll /r:System.Management.dll /r:System.Drawing.dll /r:System.Core.dll /r:System.dll /target:winexe "/out:$guard" @files
if($LASTEXITCODE){throw 'compile error / 编译失败'}
$pluginGuard=Join-Path $watchRoot 'catalog\plugins\codex-link-watch'
Copy-Item -LiteralPath $guard -Destination (Join-Path $pluginGuard 'CodexLinkWatch.exe') -Force
