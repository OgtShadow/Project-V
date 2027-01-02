# Puts V in its own folder, so that it starts together with Windows and needs no PowerShell window.
# Run it again after "git pull" to update V. The settings, the conversation, the journals and the grants stay.
#   scripts/install.ps1            installs or updates V and starts it
#   scripts/install.ps1 -Model x   uses this model from "ollama list" when .env does not exist yet
#   scripts/install.ps1 -Remove    removes the programs; the core in Docker and all data stay
# ASCII only, because Windows PowerShell reads files without BOM as ANSI.
param([string]$Model, [switch]$Remove)

$ErrorActionPreference = 'Stop'
Set-Location (Join-Path $PSScriptRoot '..')
. (Join-Path $PSScriptRoot 'settings.ps1')

$root = Join-Path $env:LOCALAPPDATA 'Programs\ProjectV'
$shortcut = Join-Path ([Environment]::GetFolderPath('Programs')) 'Project V.lnk'
$run = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'

# Two nodes would fight for one connection. Returns the program that was stopped.
function Stop-Installed {
    $running = @(Get-Process ProjectV.Desktop -ErrorAction SilentlyContinue)
    if (-not $running) { return }
    Start-Process $running[0].Path '--exit' -Wait
    $running | Wait-Process -Timeout 30
    $running[0].Path
}

function Remove-Versions([string]$Except) {
    # A program opened by V may still use its old folder. The next update removes it then.
    Get-ChildItem $root -Directory -ErrorAction SilentlyContinue | Where-Object { $_.FullName -ne $Except } |
        ForEach-Object { Remove-Item $_.FullName -Recurse -Force -ErrorAction SilentlyContinue }
}

$others = @(Get-Process ProjectV.Desktop, ProjectV.Node -ErrorAction SilentlyContinue | Where-Object { $_.Path -and -not $_.Path.StartsWith("$root\") })
if ($others) { throw "V runs from another folder: $($others[0].Path). Write exit in its PowerShell window and run this script again." }

if ($Remove) {
    Stop-Installed | Out-Null
    Remove-ItemProperty $run ProjectV -ErrorAction SilentlyContinue
    if (Test-Path $shortcut) { Remove-Item $shortcut }
    Remove-Versions
    Write-Host 'V is removed. The core still runs in Docker and keeps the data: docker compose down stops it.'
    return
}

$token = Get-Settings $Model
$first = -not (Test-Path $shortcut)
# Every version has a folder of its own, because Windows does not let to replace files and folders in use.
$folder = Join-Path $root (Get-Date -Format 'yyyyMMdd-HHmmss')
$program = Join-Path $folder 'ProjectV.Desktop.exe'

# Everything is built before the running V is stopped, so a build that fails changes nothing.
Invoke-Step { docker compose build }
Invoke-Step { dotnet publish src/ProjectV.Desktop -c Release -o $folder --nologo -v quiet }
Invoke-Step { dotnet publish src/ProjectV.Node -c Release -o "$folder\node" --nologo -v quiet }
foreach ($module in Get-ChildItem modules -Directory | Where-Object { -not $_.Name.StartsWith('_') }) {
    if ((Get-Content "$($module.FullName)\module.json" -Raw -Encoding UTF8 | ConvertFrom-Json).runsOn -ne 'desktop') { continue }
    # Forward slashes: a backslash before the quotation mark would spoil the argument.
    $modules = "$folder\modules\".Replace('\', '/')
    Invoke-Step { dotnet build "$($module.FullName)\src" -c Release "-p:ModuleOutputRoot=$modules" --nologo -v quiet }
}
Set-Content "$folder\token" $token -Encoding ascii -NoNewline

$previous = Stop-Installed
try { Invoke-Step { docker compose up -d } }
catch {
    if ($previous) { Start-Process explorer.exe "`"$previous`"" }
    throw
}

# An update keeps what the user chose in the settings of V: without this value V does not start with Windows.
if ($first -or (Get-ItemProperty $run).ProjectV) { Set-ItemProperty $run ProjectV "`"$program`" --startup" }
$link = (New-Object -ComObject WScript.Shell).CreateShortcut($shortcut)
$link.TargetPath = $program
$link.Description = 'Project V'
$link.Save()

# Explorer starts it, so V does not inherit the variables of this window.
Start-Process explorer.exe "`"$program`""
Remove-Versions $folder
Write-Host 'V is ready: Win + Alt + V. This window can be closed.'
if ($first) { Write-Host 'V starts together with Windows, and starts Docker Desktop and Ollama when they do not start by themselves. The switch is in the settings of V.' }
