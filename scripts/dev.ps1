# For work on the code. For everyday use there is install.ps1.
# Starts the core in Docker, the node with the chat and the quick bar (Win + Alt + V) on this computer.
# "exit" or Ctrl+C stops the node and the bar.
#   scripts/dev.ps1            node with your modules
#   scripts/dev.ps1 -Sample    node with the sample module, for the Bruno collection
#   scripts/dev.ps1 -Model x   uses this model from "ollama list", also instead of the one in .env
# ASCII only, because Windows PowerShell reads files without BOM as ANSI.
param([switch]$Sample, [string]$Model)

$ErrorActionPreference = 'Stop'
Set-Location (Join-Path $PSScriptRoot '..')

. (Join-Path $PSScriptRoot 'settings.ps1')

$installed = Join-Path $env:LOCALAPPDATA 'Programs\ProjectV'
if (Get-Process ProjectV.Desktop -ErrorAction SilentlyContinue | Where-Object { $_.Path -and $_.Path.StartsWith("$installed\") }) {
    throw 'The installed V is running and uses the same port. Close it first: the icon next to the clock, Zakoncz.'
}

$token = Get-Settings $Model
Set-Content tests/bruno/.env "PROJECTV_TOKEN=$token" -Encoding ascii

# Docker prefers a variable of this window to the one in .env.
if ($Model) { $env:OLLAMA_MODEL = $Model }

Invoke-Step { docker compose up -d --build }
Invoke-Step { dotnet build --nologo -v quiet }

$folder = if ($Sample) { 'sample-modules' } else { 'modules' }
$env:PROJECTV_TOKEN = $token
$env:PROJECTV_MODULES = Join-Path (Get-Location) "artifacts/$folder"

# The bar is a separate program, so its failure does not stop the node. The sample module needs only the console.
$desktop = $null
if (-not $Sample) { $desktop = Start-Process src/ProjectV.Desktop/bin/Debug/net10.0-windows/ProjectV.Desktop.exe -PassThru }
try {
    dotnet run --no-build --project src/ProjectV.Node
}
finally {
    if ($desktop -and -not $desktop.HasExited) { Stop-Process $desktop }
}
