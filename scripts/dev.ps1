# Starts the core in Docker, the node with the chat and the quick bar (Win + Alt + V) on this computer.
# "exit" or Ctrl+C stops the node and the bar.
#   scripts/dev.ps1            node with your modules
#   scripts/dev.ps1 -Sample    node with the sample module, for the Bruno collection
#   scripts/dev.ps1 -Model x   uses this model from "ollama list", also instead of the one in .env
# ASCII only, because Windows PowerShell reads files without BOM as ANSI.
param([switch]$Sample, [string]$Model)

$ErrorActionPreference = 'Stop'
Set-Location (Join-Path $PSScriptRoot '..')

function Invoke-Step([scriptblock]$Command) {
    & $Command
    if ($LASTEXITCODE -ne 0) { throw "Command failed with exit code ${LASTEXITCODE}: $Command" }
}

if (-not (Test-Path .env)) {
    $new = [guid]::NewGuid().ToString('N') + [guid]::NewGuid().ToString('N')
    $settings = @("PROJECTV_TOKEN=$new")
    # With one model in Ollama there is nothing to choose.
    if (-not $Model -and (Get-Command ollama -ErrorAction SilentlyContinue)) {
        $models = @(ollama list | Select-Object -Skip 1 | ForEach-Object { ($_ -split '\s+')[0] } | Where-Object { $_ })
        if ($models.Count -gt 1) { throw "Ollama has several models. Run again with -Model and one of: $($models -join ', ')" }
        if ($models.Count -eq 1) { $Model = $models[0] }
    }
    if ($Model) { $settings += "OLLAMA_MODEL=$Model" }
    Set-Content .env $settings -Encoding ascii
    Write-Host 'Created .env with a random token.'
}

$line = Get-Content .env | Where-Object { $_ -match '^PROJECTV_TOKEN=.+' } | Select-Object -First 1
if (-not $line) { throw 'PROJECTV_TOKEN is empty in .env. Delete .env and run this script again.' }
Set-Content tests/bruno/.env $line -Encoding ascii

# Docker prefers a variable of this window to the one in .env.
if ($Model) { $env:OLLAMA_MODEL = $Model }

Invoke-Step { docker compose up -d --build }
Invoke-Step { dotnet build --nologo -v quiet }

$folder = if ($Sample) { 'sample-modules' } else { 'modules' }
$env:PROJECTV_TOKEN = $line.Substring('PROJECTV_TOKEN='.Length).Trim()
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
