$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $root

Write-Host "Cleaning bin/obj/.vs..."
Get-ChildItem -Recurse -Directory -Include bin,obj,.vs | Remove-Item -Recurse -Force -ErrorAction SilentlyContinue

$solutions = @(
    ".\TradingHallERP\TradingHallERP.slnx",
    ".\LoyaltyServer\LoyaltyServer.slnx",
    ".\LoyaltyDesktop\LoyaltyDesktop.slnx",
    ".\LoyaltySmsService\LoyaltySmsService.slnx",
    ".\CashDeskServer\CashDeskServer.slnx",
    ".\CashDeskDesktop\CashDeskDesktop.slnx",
    ".\CashDeskEmailService\CashDeskEmailService.slnx",
    ".\TradingHallTests\TradingHallTests.slnx"
)

foreach ($solution in $solutions) {
    Write-Host "Restoring $solution"
    dotnet restore $solution
}

foreach ($solution in $solutions) {
    Write-Host "Building $solution"
    dotnet build $solution --no-restore
}

Write-Host "Running tests..."
dotnet test .\TradingHallTests\TradingHallTests.slnx --no-build
