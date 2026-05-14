# CashDeskServer

> Общий запуск стенда в локальной сети описан в `../DEPLOYMENT_LOCAL_NETWORK.md`.

Сервер кассового модуля. Кассовый desktop обращается только к этому серверу, а сервер взаимодействует с ERP и email-сервисом.

## Состав решения

- `CashDeskServer.Api` — REST API кассового сервера, локальная SQLite-БД, интеграционные клиенты ERP и email, обработчики смен, чеков, оплат, фискализации и синхронизации.

## Основные возможности

- вход кассира через ERP;
- открытие и закрытие смены;
- создание черновика чека;
- добавление товаров по ID или штрихкоду;
- расчёт и отправка чека в ERP;
- оплата и подтверждение;
- отмена чека и отмена оплаты;
- фискализация-заглушка;
- электронный чек через `CashDeskEmailService`;
- очередь синхронизации для offline/повторных попыток;
- события обновления чека из ERP через RabbitMQ.

## Запуск

```cmd
cd CashDeskServer
dotnet build CashDeskServer.slnx
dotnet run --project CashDeskServer.Api\CashDeskServer.Api.csproj
```

## Docker

```cmd
docker build -t cashdesk-server -f CashDeskServer.Api\Dockerfile ..
```

## Тесты

Тесты находятся в `..\TradingHallTests\CashDeskServer`.
