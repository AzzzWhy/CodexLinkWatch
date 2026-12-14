$ErrorActionPreference='Stop'
$homeC=if($env:CODEX_HOME){$env:CODEX_HOME}else{Join-Path $env:USERPROFILE '.codex'}
$meter=Join-Path $homeC 'link-watch'
$stable=Join-Path $meter 'bin\CodexLinkWatch.exe'
$bk=Join-Path $meter 'startup\Codex.original.lnk'
$entry=Join-Path ([Environment]::GetFolderPath([Environment+SpecialFolder]::DesktopDirectory)) 'Codex.lnk'
if(Test-Path -LiteralPath $entry){
 $sw=New-Object -ComObject WScript.Shell
 $ln=$sw.CreateShortcut($entry)
 if($ln.TargetPath -eq $stable -and $ln.Arguments -eq '--launch'){
  if(!(Test-Path -LiteralPath $bk)){throw '缺少原快捷方式备份，未改动桌面 / Shortcut backup missing. The desktop is unchanged.'}
  $source=$sw.CreateShortcut($bk)
  if($source.TargetPath -ne "$env:windir\explorer.exe" -or $source.Arguments -ne 'shell:AppsFolder\OpenAI.Codex_2p2nqsd0c76g0!App'){throw '原快捷方式未通过校验 / Could not verify the original shortcut.'}
  Copy-Item -LiteralPath $bk -Destination $entry -Force
  if((Get-FileHash -LiteralPath $entry).Hash -ne (Get-FileHash -LiteralPath $bk).Hash){throw '快捷方式还原失败 / Could not restore the shortcut.'}
 }
}
if(Test-Path -LiteralPath $stable){
 Start-Process -FilePath $stable -ArgumentList '--exit-watch' -Wait -WindowStyle Hidden
 Start-Sleep -Seconds 2
}
$cod=(Get-Process -Name codex -ErrorAction SilentlyContinue|Where-Object {$_.Path -like '*\WindowsApps\OpenAI.Codex_*\app\resources\codex.exe'}|Select-Object -First 1).Path
if(!$cod){$pkg=Get-AppxPackage -Name OpenAI.Codex|Select-Object -First 1;if($pkg){$cod=Join-Path $pkg.InstallLocation 'app\resources\codex.exe'}}
if(!$cod -or !(Test-Path -LiteralPath $cod)){throw '找不到客户端，请从 Codex 插件菜单移除流量卫士 / Client not found. Remove LinkWatch from the Codex plugin menu.'}
$cfg=Join-Path $homeC 'config.toml'
if((Test-Path -LiteralPath $cfg) -and (Select-String -LiteralPath $cfg -SimpleMatch '[plugins."codex-link-watch@linkwatch-local"]' -Quiet)){
 & $cod plugin remove 'codex-link-watch@linkwatch-local'
 if($LASTEXITCODE){throw '插件仍被客户端占用，请先正常退出 Codex 再尝试 / Plugin in use. Quit Codex normally, then try again.'}
}
if((Test-Path -LiteralPath $cfg) -and (Select-String -LiteralPath $cfg -SimpleMatch '[marketplaces.linkwatch-local]' -Quiet)){
 & $cod plugin marketplace remove 'linkwatch-local'
 if($LASTEXITCODE){throw '流量工具插件源未移除，请检查本地源列表 / Could not remove the plugin source. Check your local sources.'}
}
Write-Host '已撤销插件和快捷方式联动。记录与备份保留在 / Integration removed. Logs and backups remain in' $meter
