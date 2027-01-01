# Starts the core in Docker and the node with the chat on this computer. "exit" or Ctrl+C stops the node.
#   scripts/dev.ps1            node with your modules
#   scripts/dev.ps1 -Sample    node with the sample module, for the Bruno collection
# ASCII only, because Windows PowerShell reads files without BOM as ANSI.
param([switch]$Sample)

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
    if (Get-Command ollama -ErrorAction SilentlyContinue) {
        $models = @(ollama list | Select-Object -Skip 1 | ForEach-Object { ($_ -split '\s+')[0] } | Where-Object { $_ })
        if ($models.Count -eq 1) { $settings += "OLLAMA_MODEL=$($models[0])" }
    }
    Set-Content .env $settings -Encoding ascii
    Write-Host 'Created .env with a random token.'
}

$line = Get-Content .env | Where-Object { $_ -match '^PROJECTV_TOKEN=.+' } | Select-Object -First 1
if (-not $line) { throw 'PROJECTV_TOKEN is empty in .env. Delete .env and run this script again.' }
Set-Content tests/bruno/.env $line -Encoding ascii

Invoke-Step { docker compose up -d --build }
Invoke-Step { dotnet build --nologo -v quiet }

$folder = if ($Sample) { 'sample-modules' } else { 'modules' }
$env:PROJECTV_TOKEN = $line.Substring('PROJECTV_TOKEN='.Length).Trim()
$env:PROJECTV_MODULES = Join-Path (Get-Location) "artifacts/$folder"
dotnet run --no-build --project src/ProjectV.Node
