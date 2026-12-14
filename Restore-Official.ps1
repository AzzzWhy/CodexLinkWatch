# English entry point. Both names run the same script.
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
& (Join-Path $PSScriptRoot '下次使用官方原版.ps1')
