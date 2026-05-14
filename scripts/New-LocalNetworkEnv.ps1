param(
    [string]$ServerDeviceIp = "127.0.0.1",
    [string]$ClientDeviceIp = "127.0.0.1",
    [string]$WorkstationCode = "WS-TEST-01",
    [string]$Path = "",
    [switch]$Force
)

$ErrorActionPreference = "Stop"
$Root = Split-Path -Parent $PSScriptRoot

if ([string]::IsNullOrWhiteSpace($Path)) {
    $Path = Join-Path $Root ".env.local-network"
}
elseif (-not [System.IO.Path]::IsPathRooted($Path)) {
    $Path = Join-Path $Root $Path
}

if ((Test-Path -LiteralPath $Path) -and -not $Force) {
    Write-Host "File already exists: $Path"
    Write-Host "Add -Force if you want to recreate it."
    exit 0
}

$lines = @(
    "# Local stand settings. Change this file for your network.",
    "SERVER_DEVICE_IP=$ServerDeviceIp",
    "CLIENT_DEVICE_IP=$ClientDeviceIp",
    "TRADING_HALL_DOCKER_NETWORK=trading_hall_net",
    "ASPNETCORE_ENVIRONMENT=Development",
    "",
    "ERP_PUBLIC_URL=http://$ServerDeviceIp`:8081",
    "LOYALTY_PUBLIC_URL=http://$ServerDeviceIp`:8082",
    "CASHDESK_PUBLIC_URL=http://$ServerDeviceIp`:8083",
    "SMS_PUBLIC_URL=http://$ServerDeviceIp`:8084",
    "EMAIL_PUBLIC_URL=http://$ServerDeviceIp`:8085",
    "",
    "ERP_INTERNAL_URL=http://erp-api:8080",
    "SMS_INTERNAL_URL=http://loyalty-sms-api:8080",
    "EMAIL_INTERNAL_URL=http://cashdesk-email-api:8080",
    "",
    "ERP_HTTP_PORT=8081",
    "LOYALTY_HTTP_PORT=8082",
    "CASHDESK_HTTP_PORT=8083",
    "SMS_HTTP_PORT=8084",
    "EMAIL_HTTP_PORT=8085",
    "",
    "ERP_DB_NAME=erpdb",
    "ERP_DB_USER=postgres",
    "ERP_DB_PASSWORD=postgres",
    "ERP_POSTGRES_PUBLIC_PORT=5433",
    "ERP_POSTGRES_VOLUME=trading_hall_erp_pg_data",
    "",
    "LOYALTY_DB_NAME=loyaltydb",
    "LOYALTY_DB_USER=postgres",
    "LOYALTY_DB_PASSWORD=postgres",
    "LOYALTY_POSTGRES_PUBLIC_PORT=5434",
    "LOYALTY_POSTGRES_VOLUME=trading_hall_loyalty_pg_data",
    "",
    "RABBITMQ_HOST=rabbitmq",
    "RABBITMQ_PUBLIC_HOST=$ServerDeviceIp",
    "RABBITMQ_PORT=5672",
    "RABBITMQ_MANAGEMENT_PORT=15672",
    "RABBITMQ_USERNAME=guest",
    "RABBITMQ_PASSWORD=guest",
    "RABBITMQ_RECEIPT_UPDATES_EXCHANGE=erp.cashdesk.receipts",
    "RABBITMQ_RECEIPT_UPDATES_ROUTING_KEY=receipt.updated",
    "",
    "JWT_ISSUER=trading-hall",
    "JWT_AUDIENCE=trading-hall-clients",
    "JWT_SIGNING_KEY=SuperSecretSigningKey_ForTradingHall_2026",
    "INTERNAL_API_SHARED_KEY=internal-shared-key",
    "",
    "WORKSTATION_CODE=$WorkstationCode",
    "CASHDESK_RABBITMQ_ENABLED=true",
    "CASHDESK_SQLITE_VOLUME=trading_hall_cashdesk_data"
)

[System.IO.File]::WriteAllLines($Path, $lines, [System.Text.UTF8Encoding]::new($false))
Write-Host "Settings file created: $Path"
Write-Host "Server device IP: $ServerDeviceIp"
Write-Host "Desktop WorkstationCode: $WorkstationCode"
