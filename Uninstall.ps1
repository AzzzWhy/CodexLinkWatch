# English entry point. Both names run the same script.
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
& (Join-Path $PSScriptRoot '卸载.ps1')
