# Creates a new module from modules/_template, with tests, documentation and Bruno requests.
#   scripts/new-module.ps1 weather "Pogoda dla wybranej miejscowosci"
#   scripts/new-module.ps1 files "Porzadkowanie plikow" -RunsOn desktop
# ASCII only, because Windows PowerShell reads files without BOM as ANSI.
param(
    [Parameter(Mandatory)][string]$Name,
    [Parameter(Mandatory)][string]$Description,
    [ValidateSet('core', 'desktop')][string]$RunsOn = 'core'
)

$ErrorActionPreference = 'Stop'
if ($Name -cnotmatch '^[a-z][a-z0-9]*$') { throw 'The name may have only small letters and digits and must start with a letter.' }
if ($Description -match '["\\]') { throw 'The description must not contain quotes or backslashes.' }

$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$template = Join-Path $root 'modules/_template'
$module = Join-Path $root "modules/$Name"
$document = Join-Path $root "docs/umiejetnosci/$Name.md"
$requests = Join-Path $root "tests/bruno/modules/$Name"
foreach ($path in $module, $requests) { if (Test-Path $path) { throw "Already exists: $path" } }

$pascal = $Name.Substring(0, 1).ToUpperInvariant() + $Name.Substring(1)

function Copy-Template([string]$From, [string]$To) {
    # .NET reads and writes UTF-8 without BOM in every version of PowerShell.
    $text = [IO.File]::ReadAllText($From)
    $text = $text.Replace('XModule', $pascal).Replace('xmodule', $Name).Replace('MODULE_DESCRIPTION', $Description).Replace('MODULE_RUNS_ON', $RunsOn)
    New-Item -ItemType Directory -Force (Split-Path $To) | Out-Null
    [IO.File]::WriteAllText($To, $text)
}

Copy-Template "$template/module.json" "$module/module.json"
foreach ($folder in 'src', 'tests') {
    Get-ChildItem "$template/$folder" -File | ForEach-Object {
        Copy-Template $_.FullName "$module/$folder/$($_.Name.Replace('XModule', $pascal))"
    }
}
Get-ChildItem "$template/bruno" -File | ForEach-Object { Copy-Template $_.FullName "$requests/$($_.Name)" }

# The module is planned first, so its document may be there already.
if (Test-Path $document) { Write-Host "Kept the existing document docs/umiejetnosci/$Name.md" }
else { Copy-Template "$template/docs.md" $document }

foreach ($folder in 'src', 'tests') {
    $project = (Get-ChildItem "$module/$folder" -Filter *.csproj).FullName
    dotnet sln "$root/ProjectV.sln" add --include-references false --solution-folder modules $project
    if ($LASTEXITCODE -ne 0) { throw 'Could not add the project to ProjectV.sln.' }
}

Write-Host "Created modules/$Name. Next: describe the tools in docs/umiejetnosci/$Name.md, then module.json and the code."
