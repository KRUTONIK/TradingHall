param(
    [string]$EnvFile = ".env.local-network"
)

$ErrorActionPreference = "Stop"
$Root = Split-Path -Parent $PSScriptRoot

if (-not [System.IO.Path]::IsPathRooted($EnvFile)) {
    $EnvFile = Join-Path $Root $EnvFile
}

function Get-EnvValue {
    param(
        [string]$Name,
        [string]$Default
    )

    if (-not (Test-Path -LiteralPath $EnvFile)) {
        return $Default
    }

    foreach ($line in Get-Content -LiteralPath $EnvFile) {
        $trimmed = $line.Trim()
        if ($trimmed.Length -eq 0 -or $trimmed.StartsWith("#")) {
            continue
        }

        $parts = $trimmed.Split("=", 2)
        if ($parts.Count -eq 2 -and $parts[0].Trim() -eq $Name) {
            return $parts[1].Trim().Trim('"').Trim("'")
        }
    }

    return $Default
}

$NetworkName = Get-EnvValue -Name "TRADING_HALL_DOCKER_NETWORK" -Default "trading_hall_net"

& docker network inspect $NetworkName *> $null
if ($LASTEXITCODE -eq 0) {
    Write-Host "Docker network already exists: $NetworkName"
    exit 0
}

& docker network create $NetworkName | Out-Null
if ($LASTEXITCODE -ne 0) {
    throw "Could not create Docker network $NetworkName"
}

Write-Host "Docker network created: $NetworkName"
