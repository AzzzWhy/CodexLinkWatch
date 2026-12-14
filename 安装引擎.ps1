[CmdletBinding()]
param([string]$CodexPath='', [switch]$CheckOnly)
$ErrorActionPreference='Stop'
$root=Join-Path $PSScriptRoot 'WSS'
$info=Get-Content -LiteralPath (Join-Path $root 'runtime.json') -Raw -Encoding UTF8|ConvertFrom-Json
if($info.version -ne '0.177.4'){throw '本包的客户端版本不匹配'}
$homeC=if($env:CODEX_HOME){$env:CODEX_HOME}else{Join-Path $env:USERPROFILE '.codex'}
$meter=Join-Path $homeC 'link-watch'
$dir=Join-Path $meter 'engines\0.177.4-wss-meter'
$pkg=Get-AppxPackage -Name 'OpenAI.Codex' |Select-Object -First 1
if(!$pkg){throw '需要先安装官方 Codex 桌面端'}
$stock=Join-Path $pkg.InstallLocation 'app\resources\codex.exe'
if($CodexPath -and $CodexPath -ne $stock){throw '未匹配本机商店安装目录'}
if((Get-FileHash -LiteralPath $stock -Algorithm SHA256).Hash -ne $info.officialSha256){throw '当前官方客户端与此专用版不配套，未更改原版。'}
if((Get-AuthenticodeSignature -LiteralPath $stock).Status -ne 'Valid'){throw '原始客户端签名核对失败'}
$aliasFile=Join-Path $env:LOCALAPPDATA 'Microsoft\WindowsApps\OpenAI.Codex_2p2nqsd0c76g0\chatgpt-desktop.exe'
if(!(Test-Path -LiteralPath $aliasFile)){throw '官方桌面端的执行别名未启用，未安装专用引擎。'}
$helperNames=@('codex-code-mode-host.exe','codex-command-runner.exe','codex-windows-sandbox-service.exe','codex-windows-sandbox-setup.exe','rg.exe')
$source=@{}
foreach ($name in @('codex.exe')+$helperNames){
 $file=if($name -eq 'codex.exe'){Join-Path $root $name}else{Join-Path (Split-Path -Parent $stock) $name}
 if(!(Test-Path -LiteralPath $file) -or (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -ne $info.hashes.$name){throw "文件缺失或校验失败 $name"}
 if($name -ne 'codex.exe' -and (Get-AuthenticodeSignature -LiteralPath $file).Status -ne 'Valid'){throw "官方组件签名核对失败 $name"}
 $source[$name]=$file
}
if($CheckOnly){Write-Host "通过。商店版 $($pkg.Version) 的原版引擎、签名、5 个辅助文件、桌面执行别名和独立引擎均已核对。";return}
[void][IO.Directory]::CreateDirectory($dir)
foreach($name in $helperNames+@('codex.exe')){
 $dest=Join-Path $dir $name
 if((Test-Path -LiteralPath $dest) -and (Get-FileHash -LiteralPath $dest -Algorithm SHA256).Hash -eq $info.hashes.$name){continue}
 $staged=Join-Path $dir ($name+'.'+[guid]::NewGuid().ToString('N')+'.new')
 Copy-Item -LiteralPath $source[$name] -Destination $staged
 if((Get-FileHash -LiteralPath $staged -Algorithm SHA256).Hash -ne $info.hashes.$name){throw "复制核验失败 $name"}
 if(Test-Path -LiteralPath $dest){[IO.File]::Replace($staged,$dest,($dest+'.previous-'+[guid]::NewGuid().ToString('N')))}else{[IO.File]::Move($staged,$dest)}
}
$preference=Join-Path $meter 'preferred-engine.txt'
if(!(Test-Path -LiteralPath $preference)){[IO.File]::WriteAllText($preference,'wss-only',[Text.Encoding]::ASCII)}
"已校验并安装独立引擎，官方原件未变更。下次由流量卫士启动时读取所选版本。"
