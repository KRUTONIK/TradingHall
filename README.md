# TradingHall local network stand

Главная инструкция по запуску проекта в режиме "серверное устройство + desktop-клиентское устройство":

```text
DEPLOYMENT_LOCAL_NETWORK.md
```

Короткий путь для Windows:

```cmd
powershell -ExecutionPolicy Bypass -File .\scripts\New-LocalNetworkEnv.ps1 -ServerDeviceIp 192.168.1.10 -ClientDeviceIp 192.168.1.20
start-server-stand.cmd
write-desktop-config.cmd -ServerDeviceIp 192.168.1.10 -WorkstationCode WS-TEST-01
```

CashDeskServer в Docker остаётся на SQLite: файл БД хранится в volume `trading_hall_cashdesk_data`.
