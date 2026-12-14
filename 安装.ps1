$ErrorActionPreference='Stop'
$watchRoot=$PSScriptRoot
$guard=Join-Path $watchRoot 'CodexLinkWatch.exe'
$catGuard=Join-Path $watchRoot 'catalog'
$homeC=if($env:CODEX_HOME){$env:CODEX_HOME}else{Join-Path $env:USERPROFILE '.codex'}
$meter=Join-Path $homeC 'link-watch'
$cod=(Get-Process -Name codex -ErrorAction SilentlyContinue|Where-Object {$_.Path -like '*\WindowsApps\OpenAI.Codex_*\app\resources\codex.exe'}|Select-Object -First 1).Path
if(!$cod){$pkg=Get-AppxPackage -Name OpenAI.Codex|Select-Object -First 1;if($pkg){$cod=Join-Path $pkg.InstallLocation 'app\resources\codex.exe'}}
if(!$cod -or !(Test-Path -LiteralPath $cod)){throw '未找到桌面版 Codex / Codex desktop was not found.'}
if(!(Test-Path -LiteralPath $guard)){throw '缺少 CodexLinkWatch.exe / CodexLinkWatch.exe is missing.'}
$bin=Join-Path $meter 'bin'
$stable=Join-Path $bin 'CodexLinkWatch.exe'
$safe=Join-Path $meter 'startup'
$bk=Join-Path $safe 'Codex.original.lnk'
[void][IO.Directory]::CreateDirectory($bin)
[void][IO.Directory]::CreateDirectory($safe)
$cfg=Join-Path $homeC 'config.toml'
if((Test-Path -LiteralPath $cfg) -and (Select-String -LiteralPath $cfg -SimpleMatch '[marketplaces.linkwatch-local]' -Quiet)){
 $src=(Get-Content -LiteralPath $cfg -Encoding UTF8 | Select-String -SimpleMatch '[marketplaces.linkwatch-local]' -Context 0,3).Context.PostContext -join ' '
 if(!$src.Replace('\\','\').Contains($catGuard)){throw '此电脑已从另一目录安装流量卫士。请使用原目录维护，或先从原目录卸载。 / Another folder already provides LinkWatch. Maintain or uninstall it from that folder first.'}
}
& (Join-Path $watchRoot '安装引擎.ps1') -CodexPath $cod
if(!(Test-Path -LiteralPath $stable) -or (Get-FileHash -LiteralPath $guard).Hash -ne (Get-FileHash -LiteralPath $stable).Hash){
 if(Test-Path -LiteralPath $stable){
  $p=Start-Process -FilePath $stable -ArgumentList '--exit-watch' -WindowStyle Hidden -Wait -PassThru
  Start-Sleep -Milliseconds 2200
 }
 Copy-Item -LiteralPath $guard -Destination $stable -Force
}
if(!(Test-Path -LiteralPath $cfg) -or !(Select-String -LiteralPath $cfg -SimpleMatch '[marketplaces.linkwatch-local]' -Quiet)){
 & $cod plugin marketplace add "$catGuard"
 if($LASTEXITCODE){throw '本地插件源注册失败 / Could not register the local plugin source.'}
}
& $cod plugin add 'codex-link-watch@linkwatch-local'
if($LASTEXITCODE){throw '插件安装失败 / Could not install the plugin.'}
$entry=Join-Path ([Environment]::GetFolderPath([Environment+SpecialFolder]::DesktopDirectory)) 'Codex.lnk'
if(Test-Path -LiteralPath $entry){
 $sw=New-Object -ComObject WScript.Shell
 $ln=$sw.CreateShortcut($entry)
 if($ln.TargetPath -eq "$env:windir\explorer.exe" -and $ln.Arguments -eq 'shell:AppsFolder\OpenAI.Codex_2p2nqsd0c76g0!App'){
  if(!(Test-Path -LiteralPath $bk)){Copy-Item -LiteralPath $entry -Destination $bk}
  if((Get-FileHash -LiteralPath $entry).Hash -ne (Get-FileHash -LiteralPath $bk).Hash){throw '快捷方式与备份不一致，原状保留 / Shortcut and backup differ. The shortcut was left unchanged.'}
  $ln.TargetPath=$stable
  $ln.Arguments='--launch'
  $ln.WorkingDirectory=$bin
  $ln.Description='打开 Codex，同时启动本地流量记录 / Open Codex and start local traffic monitoring.'
  $ln.Save()
 }
}
if(Get-Process -Name ChatGPT -ErrorAction SilentlyContinue){
 Start-Process -FilePath $stable -ArgumentList '--watch' -WindowStyle Hidden
}
Write-Host '流量卫士已接入 Codex，日志目录为 / LinkWatch installed. Log folder' $meter
