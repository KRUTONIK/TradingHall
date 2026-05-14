param(
    [string]$ServerDeviceIp = "",
    [string]$WorkstationCode = "",
    [string]$RabbitMqUsername = "",
    [string]$RabbitMqPassword = "",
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

if ([string]::IsNullOrWhiteSpace($ServerDeviceIp)) {
    $ServerDeviceIp = Get-EnvValue -Name "SERVER_DEVICE_IP" -Default "127.0.0.1"
}

if ([string]::IsNullOrWhiteSpace($WorkstationCode)) {
    $WorkstationCode = Get-EnvValue -Name "WORKSTATION_CODE" -Default "WS-TEST-01"
}

if ([string]::IsNullOrWhiteSpace($RabbitMqUsername)) {
    $RabbitMqUsername = Get-EnvValue -Name "RABBITMQ_USERNAME" -Default "guest"
}

if ([string]::IsNullOrWhiteSpace($RabbitMqPassword)) {
    $RabbitMqPassword = Get-EnvValue -Name "RABBITMQ_PASSWORD" -Default "guest"
}

$cashdeskConfig = [ordered]@{
    CashDeskApi = [ordered]@{
        BaseUrl = "http://$ServerDeviceIp`:8083"
    }
    Workstation = [ordered]@{
        WorkstationCode = $WorkstationCode
    }
}

$loyaltyConfig = [ordered]@{
    Desktop = [ordered]@{
        LoyaltyBaseUrl = "http://$ServerDeviceIp`:8082/"
        WorkstationCode = $WorkstationCode
        MachineName = "DESKTOP-WINFORMS"
        RabbitMqHost = $ServerDeviceIp
        RabbitMqUsername = $RabbitMqUsername
        RabbitMqPassword = $RabbitMqPassword
        PurchaseInboxExchange = "erp.desktop.receipts"
        PurchaseInboxQueueName = ""
        PurchaseInboxRoutingKey = ""
        CalculationExchange = "desktop.cashdesk.calculations"
        CalculationRoutingKey = ""
    }
}

$cashdeskPath = Join-Path $Root "CashDeskDesktop\CashDeskDesktop.App\appsettings.local.json"
$loyaltyPath = Join-Path $Root "LoyaltyDesktop\LoyaltyDesktop.App\appsettings.local.json"

$cashdeskConfig | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $cashdeskPath -Encoding UTF8
$loyaltyConfig | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $loyaltyPath -Encoding UTF8

Write-Host "Created: $cashdeskPath"
Write-Host "Created: $loyaltyPath"
Write-Host "CashDeskDesktop -> http://$ServerDeviceIp`:8083"
Write-Host "LoyaltyDesktop  -> http://$ServerDeviceIp`:8082 and RabbitMQ $ServerDeviceIp`:5672"
Write-Host "WorkstationCode in both desktop clients: $WorkstationCode"
