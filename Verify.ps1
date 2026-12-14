# English entry point. Both names run the same script.
[CmdletBinding()]
param([switch]$OnlyFiles)
$ErrorActionPreference = 'Stop'
& (Join-Path $PSScriptRoot '预检.ps1') -OnlyFiles:$OnlyFiles
