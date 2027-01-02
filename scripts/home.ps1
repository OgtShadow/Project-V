# The simulated home, described in docs/symulowany-dom.md. It works without V and V works without it.
#   scripts/home.ps1           builds and starts it, and shows the page with the user and the password
#   scripts/home.ps1 -Reset    returns all devices to the initial state
#   scripts/home.ps1 -Check    tries every device, about a minute, ends with the initial state
#   scripts/home.ps1 -Stop     stops it, the state of the devices stays
#   scripts/home.ps1 -New      deletes the home with its accounts and history, and builds it again
# ASCII only, because Windows PowerShell reads files without BOM as ANSI.
param([switch]$Reset, [switch]$Check, [switch]$Stop, [switch]$New)

$ErrorActionPreference = 'Stop'
Set-Location (Join-Path $PSScriptRoot '..')

. (Join-Path $PSScriptRoot 'settings.ps1')

# docker-compose.yml requires the token of the core, which this script never starts.
if (-not (Test-Path .env) -and -not $env:PROJECTV_TOKEN) { $env:PROJECTV_TOKEN = 'not-used-by-the-simulated-home' }

# Polish names of devices in the answers.
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8

if ($Stop) {
    Invoke-Step { docker compose --profile home stop homeassistant }
    return
}
if ($New) {
    # Only the container and the volume of the simulation. The data of V is in core_data.
    Invoke-Step { docker compose --profile home rm --stop --force homeassistant }
    $volume = docker volume ls --quiet --filter name=^projectv_home_data$
    if ($volume) { Invoke-Step { docker volume rm $volume } }
}

Invoke-Step { docker compose --profile home up -d --build homeassistant }
if ($Reset) { Invoke-Step { docker compose --profile home exec -T homeassistant python3 /simulated-home/setup.py reset } }
else { Invoke-Step { docker compose --profile home exec -T homeassistant python3 /simulated-home/setup.py } }
if ($Check) { Invoke-Step { docker compose --profile home exec -T homeassistant python3 /simulated-home/check.py } }
