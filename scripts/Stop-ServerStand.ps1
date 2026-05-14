param(
    [string]$EnvFile = ".env.local-network",
    [switch]$RemoveVolumes
)

$ErrorActionPreference = "Stop"
$Root = Split-Path -Parent $PSScriptRoot

if (-not [System.IO.Path]::IsPathRooted($EnvFile)) {
    $EnvFile = Join-Path $Root $EnvFile
}

Set-Location $Root

function Invoke-ComposeDown {
    param(
        [string]$Project,
        [string]$File
    )

    $composeArgs = @("compose")
    if (Test-Path -LiteralPath $EnvFile) {
        $composeArgs += @("--env-file", $EnvFile)
    }

    $composeArgs += @("-p", $Project, "-f", $File, "down")
    if ($RemoveVolumes) {
        $composeArgs += "-v"
    }

    Write-Host ""
    Write-Host "Stopping: $File"
    & docker @composeArgs
    if ($LASTEXITCODE -ne 0) {
        throw "Could not stop $File"
    }
}

Invoke-ComposeDown -Project "tradinghall-cashdesk" -File "compose.cashdesk-server.yml"
Invoke-ComposeDown -Project "tradinghall-loyalty" -File "compose.loyalty-server.yml"
Invoke-ComposeDown -Project "tradinghall-email" -File "compose.email.yml"
Invoke-ComposeDown -Project "tradinghall-sms" -File "compose.sms.yml"
Invoke-ComposeDown -Project "tradinghall-erp" -File "compose.erp.yml"

if ($RemoveVolumes) {
    Write-Host ""
    Write-Host "Containers stopped, volumes removed too."
}
else {
    Write-Host ""
    Write-Host "Containers stopped. PostgreSQL data and SQLite volume are saved."
}
