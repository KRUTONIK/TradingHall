# Запуск стенда в локальной сети

Эта инструкция для режима, где серверные части работают на одном устройстве, а desktop-клиенты могут запускаться на другом устройстве в той же сети.

## Роли устройств

- Серверное устройство: машина, где запускаются Docker-контейнеры ERP, PostgreSQL ERP, RabbitMQ, LoyaltyServer, PostgreSQL Loyalty, CashDeskServer, LoyaltySmsService и CashDeskEmailService.
- Клиентское устройство: машина, где запускаются `CashDeskDesktop` и `LoyaltyDesktop`.

На одном компьютере тоже можно запускать всё сразу. Тогда IP можно оставить `127.0.0.1`.

## Где менять IP

Главный файл настроек для серверного стенда:

```text
.env.local-network
```

Его можно создать командой:

```cmd
powershell -ExecutionPolicy Bypass -File .\scripts\New-LocalNetworkEnv.ps1 -ServerDeviceIp 192.168.1.10 -ClientDeviceIp 192.168.1.20
```

Где `192.168.1.10` - IP серверного устройства, а `192.168.1.20` - IP клиентского устройства, если его хочется явно записать для себя.

Если файл уже создан, меняйте в нём:

```text
SERVER_DEVICE_IP=192.168.1.10
CLIENT_DEVICE_IP=192.168.1.20
ERP_PUBLIC_URL=http://192.168.1.10:8081
LOYALTY_PUBLIC_URL=http://192.168.1.10:8082
CASHDESK_PUBLIC_URL=http://192.168.1.10:8083
SMS_PUBLIC_URL=http://192.168.1.10:8084
EMAIL_PUBLIC_URL=http://192.168.1.10:8085
RABBITMQ_PUBLIC_HOST=192.168.1.10
```

Внутри Docker сервисы ходят друг к другу по именам контейнеров/сервисов:

```text
erp-api
loyalty-api
cashdesk-api
loyalty-sms-api
cashdesk-email-api
rabbitmq
```

## Общая Docker-сеть

Все compose-файлы используют одну сеть:

```text
trading_hall_net
```

Создать её можно отдельно:

```cmd
prepare-docker-network.cmd
```

Скрипт запуска серверного стенда тоже создаёт сеть автоматически.

## Compose-файлы по группам

- `compose.erp.yml` - ERP + `erp-postgres` + `rabbitmq`;
- `compose.loyalty-server.yml` - LoyaltyServer + `loyalty-postgres`;
- `compose.cashdesk-server.yml` - CashDeskServer без PostgreSQL, с SQLite в Docker volume;
- `compose.sms.yml` - LoyaltySmsService;
- `compose.email.yml` - CashDeskEmailService.

`docker-compose.yml` и `docker-compose.stack.yml` оставлены как полный стенд, но основной удобный запуск теперь идёт через отдельные compose-файлы и скрипты.

## Запуск серверного устройства

1. Создайте `.env.local-network` под свою сеть:

```cmd
powershell -ExecutionPolicy Bypass -File .\scripts\New-LocalNetworkEnv.ps1 -ServerDeviceIp 192.168.1.10 -ClientDeviceIp 192.168.1.20
```

2. Запустите серверный стенд:

```cmd
start-server-stand.cmd
```

Скрипт запускает группы в таком порядке:

1. ERP + PostgreSQL ERP + RabbitMQ;
2. LoyaltySmsService;
3. CashDeskEmailService;
4. LoyaltyServer + PostgreSQL Loyalty;
5. CashDeskServer.

Остановить стенд:

```cmd
stop-server-stand.cmd
```

Данные PostgreSQL и SQLite-volume при обычной остановке сохраняются. Если нужно удалить volumes, используйте:

```cmd
powershell -ExecutionPolicy Bypass -File .\scripts\Stop-ServerStand.ps1 -RemoveVolumes
```

## Порты на серверном устройстве

На серверной машине должны быть доступны:

| Сервис | Порт | Проверка |
| --- | ---: | --- |
| ERP | 8081 | `http://IP_ПЕРВОГО_УСТРОЙСТВА:8081/swagger` |
| LoyaltyServer | 8082 | `http://IP_ПЕРВОГО_УСТРОЙСТВА:8082/swagger` |
| CashDeskServer | 8083 | `http://IP_ПЕРВОГО_УСТРОЙСТВА:8083/swagger` |
| LoyaltySmsService | 8084 | `http://IP_ПЕРВОГО_УСТРОЙСТВА:8084/swagger` |
| CashDeskEmailService | 8085 | `http://IP_ПЕРВОГО_УСТРОЙСТВА:8085/swagger` |
| RabbitMQ | 5672 | подключение приложений |
| RabbitMQ Management UI | 15672 | `http://IP_ПЕРВОГО_УСТРОЙСТВА:15672` |
| PostgreSQL ERP | 5433 | обычно нужен только для отладки |
| PostgreSQL Loyalty | 5434 | обычно нужен только для отладки |

Логин/пароль RabbitMQ по умолчанию:

```text
guest / guest
```

## Настройка CashDeskDesktop на клиентском устройстве

Для второго устройства нужен адрес CashDeskServer:

```text
http://IP_ПЕРВОГО_УСТРОЙСТВА:8083
```

Удобный вариант - создать локальные конфиги командой:

```cmd
write-desktop-config.cmd -ServerDeviceIp 192.168.1.10 -WorkstationCode WS-TEST-01
```

Скрипт создаст:

```text
CashDeskDesktop\CashDeskDesktop.App\appsettings.local.json
LoyaltyDesktop\LoyaltyDesktop.App\appsettings.local.json
```

Для CashDeskDesktop вручную это выглядит так:

```json
{
  "CashDeskApi": {
    "BaseUrl": "http://192.168.1.10:8083"
  },
  "Workstation": {
    "WorkstationCode": "WS-TEST-01"
  }
}
```

`appsettings.local.json` не коммитится и перекрывает обычный `appsettings.json`.

## Настройка LoyaltyDesktop на клиентском устройстве

Для LoyaltyDesktop нужны:

```text
LoyaltyBaseUrl: http://IP_ПЕРВОГО_УСТРОЙСТВА:8082/
RabbitMqHost: IP_ПЕРВОГО_УСТРОЙСТВА
RabbitMQ порт: 5672
```

Пример `LoyaltyDesktop\LoyaltyDesktop.App\appsettings.local.json`:

```json
{
  "Desktop": {
    "LoyaltyBaseUrl": "http://192.168.1.10:8082/",
    "WorkstationCode": "WS-TEST-01",
    "MachineName": "DESKTOP-WINFORMS",
    "RabbitMqHost": "192.168.1.10",
    "RabbitMqUsername": "guest",
    "RabbitMqPassword": "guest",
    "PurchaseInboxExchange": "erp.desktop.receipts",
    "PurchaseInboxQueueName": "",
    "PurchaseInboxRoutingKey": "",
    "CalculationExchange": "desktop.cashdesk.calculations",
    "CalculationRoutingKey": ""
  }
}
```

Важно: `WorkstationCode` должен совпадать в `CashDeskDesktop` и `LoyaltyDesktop`. Например, в обоих ставим `WS-TEST-01`. От этого зависят очереди и routing key для desktop-сценариев.

## RabbitMQ и очереди

Один общий RabbitMQ запускается только в ERP-compose. Остальные серверы подключаются к нему по имени `rabbitmq` внутри Docker-сети, а `LoyaltyDesktop` с клиентского устройства подключается по IP серверной машины.

Названия обменников/очередей не менялись:

```text
erp.desktop.receipts
desktop.cashdesk.calculations
erp.cashdesk.receipts
erp.loyalty.commands
loyalty.erp.events
```

## CashDeskServer и SQLite

CashDeskServer остаётся на SQLite. PostgreSQL для него не добавляется.

В Docker используется строка подключения:

```text
ConnectionStrings__CashDeskLocalDb=Data Source=/app/data/cashdesk-local.db
```

Файл БД лежит в volume:

```text
trading_hall_cashdesk_data
```

Поэтому данные не пропадают после обычного перезапуска контейнера.

## Ручной запуск отдельных групп

Если не хочется использовать скрипт, порядок такой:

```cmd
prepare-docker-network.cmd
docker compose --env-file .env.local-network -p tradinghall-erp -f compose.erp.yml up -d --build
docker compose --env-file .env.local-network -p tradinghall-sms -f compose.sms.yml up -d --build
docker compose --env-file .env.local-network -p tradinghall-email -f compose.email.yml up -d --build
docker compose --env-file .env.local-network -p tradinghall-loyalty -f compose.loyalty-server.yml up -d --build
docker compose --env-file .env.local-network -p tradinghall-cashdesk -f compose.cashdesk-server.yml up -d --build
```

Остановка вручную:

```cmd
docker compose --env-file .env.local-network -p tradinghall-cashdesk -f compose.cashdesk-server.yml down
docker compose --env-file .env.local-network -p tradinghall-loyalty -f compose.loyalty-server.yml down
docker compose --env-file .env.local-network -p tradinghall-email -f compose.email.yml down
docker compose --env-file .env.local-network -p tradinghall-sms -f compose.sms.yml down
docker compose --env-file .env.local-network -p tradinghall-erp -f compose.erp.yml down
```

## Быстрая проверка связки desktop

1. Откройте Swagger серверов по IP серверной машины.
2. Откройте RabbitMQ UI: `http://IP_ПЕРВОГО_УСТРОЙСТВА:15672`.
3. На клиентском устройстве проверьте, что `CashDeskDesktop` смотрит на `http://IP_ПЕРВОГО_УСТРОЙСТВА:8083`.
4. Проверьте, что `LoyaltyDesktop` смотрит на `http://IP_ПЕРВОГО_УСТРОЙСТВА:8082/` и RabbitMQ host равен IP серверной машины.
5. Убедитесь, что `WorkstationCode` одинаковый в обоих desktop-конфигах.
6. После запуска `LoyaltyDesktop` в RabbitMQ должна появиться очередь вида `desktop.receipts.WS-TEST-01`.
## Проверка ERP Docker image

Если ERP падал с ошибкой пустого `TradingHallERP.Api.runtimeconfig.json`, пересоберите image без кэша. Dockerfile ERP должен копировать в final image только результат `dotnet publish`; runtimeconfig не создаётся вручную и не перетирается пустым файлом.

```cmd
docker compose -f docker-compose.stack.yml build --no-cache erp-api
docker compose -f docker-compose.stack.yml up -d erp-api
docker logs trading-hall-erp-api --tail 100
```

После запуска откройте Swagger:

```text
http://localhost:8081/swagger
```
