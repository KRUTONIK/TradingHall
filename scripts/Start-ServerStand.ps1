param(
    [string]$EnvFile = ".env.local-network",
    [switch]$NoBuild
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

if (-not (Test-Path -LiteralPath $EnvFile)) {
    Write-Host ".env.local-network was not found, creating one-machine defaults."
    & (Join-Path $PSScriptRoot "New-LocalNetworkEnv.ps1") -Path $EnvFile
}

& (Join-Path $PSScriptRoot "Ensure-DockerNetwork.ps1") -EnvFile $EnvFile

Set-Location $Root

function Invoke-ComposeUp {
    param(
        [string]$Project,
        [string]$File
    )

    $composeArgs = @("compose", "--env-file", $EnvFile, "-p", $Project, "-f", $File, "up", "-d")
    if (-not $NoBuild) {
        $composeArgs += "--build"
    }

    Write-Host ""
    Write-Host "Starting: $File"
    & docker @composeArgs
    if ($LASTEXITCODE -ne 0) {
        throw "Could not start $File"
    }
}

Invoke-ComposeUp -Project "tradinghall-erp" -File "compose.erp.yml"
Invoke-ComposeUp -Project "tradinghall-sms" -File "compose.sms.yml"
Invoke-ComposeUp -Project "tradinghall-email" -File "compose.email.yml"
Invoke-ComposeUp -Project "tradinghall-loyalty" -File "compose.loyalty-server.yml"
Invoke-ComposeUp -Project "tradinghall-cashdesk" -File "compose.cashdesk-server.yml"

$erpUrl = Get-EnvValue -Name "ERP_PUBLIC_URL" -Default "http://127.0.0.1:8081"
$loyaltyUrl = Get-EnvValue -Name "LOYALTY_PUBLIC_URL" -Default "http://127.0.0.1:8082"
$cashdeskUrl = Get-EnvValue -Name "CASHDESK_PUBLIC_URL" -Default "http://127.0.0.1:8083"
$smsUrl = Get-EnvValue -Name "SMS_PUBLIC_URL" -Default "http://127.0.0.1:8084"
$emailUrl = Get-EnvValue -Name "EMAIL_PUBLIC_URL" -Default "http://127.0.0.1:8085"
$rabbitHost = Get-EnvValue -Name "RABBITMQ_PUBLIC_HOST" -Default (Get-EnvValue -Name "SERVER_DEVICE_IP" -Default "127.0.0.1")
$rabbitPort = Get-EnvValue -Name "RABBITMQ_PORT" -Default "5672"
$rabbitManagementPort = Get-EnvValue -Name "RABBITMQ_MANAGEMENT_PORT" -Default "15672"

Write-Host ""
Write-Host "Server stand started. Check:"
Write-Host "ERP Swagger:          $erpUrl/swagger"
Write-Host "Loyalty Swagger:      $loyaltyUrl/swagger"
Write-Host "CashDesk Swagger:     $cashdeskUrl/swagger"
Write-Host "SMS Swagger:          $smsUrl/swagger"
Write-Host "Email Swagger:        $emailUrl/swagger"
Write-Host "RabbitMQ UI:          http://$rabbitHost`:$rabbitManagementPort"
Write-Host "RabbitMQ for desktop: $rabbitHost`:$rabbitPort"
