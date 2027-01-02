# Shared by dev.ps1 and install.ps1, which run it in the folder of the repository.
# ASCII only, because Windows PowerShell reads files without BOM as ANSI.

function Invoke-Step([scriptblock]$Command) {
    & $Command
    if ($LASTEXITCODE -ne 0) { throw "Command failed with exit code ${LASTEXITCODE}: $Command" }
}

# Returns the token. The first time it creates .env with a random one.
function Get-Settings([string]$Model) {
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
    $line.Substring('PROJECTV_TOKEN='.Length).Trim()
}
