$ErrorActionPreference='Stop'
$codexHome=if($env:CODEX_HOME){$env:CODEX_HOME}else{Join-Path $env:USERPROFILE '.codex'}
$meter=Join-Path $codexHome 'link-watch'
[void][IO.Directory]::CreateDirectory($meter)
[IO.File]::WriteAllText((Join-Path $meter 'preferred-engine.txt'),'official',[Text.Encoding]::ASCII)
Write-Host '后续桌面启动使用官方原版。当前客户端和运行中任务未变更。 / Future LinkWatch launches will use the official engine. Running tasks are unchanged.'
