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

## Тестовая оплата Stripe

Оплата картой в production-сценарии проходит через Stripe Checkout в Test Mode. Реальные деньги не списываются.

Настройки задаются через `appsettings.json` или переменные окружения:

```env
Stripe__Enabled=true
Stripe__SecretKey=
Stripe__Currency=rub
Stripe__SuccessUrl=http://localhost:8083/api/payments/stripe/success?session_id={CHECKOUT_SESSION_ID}
Stripe__CancelUrl=http://localhost:8083/api/payments/stripe/cancel?session_id={CHECKOUT_SESSION_ID}
```

Порядок проверки:

1. В Stripe Dashboard включить Test Mode и взять `SecretKey`, который начинается с `sk_test_`.
2. Записать ключ в локальный `.env` или `appsettings.local.json`.
3. Перезапустить CashDesk Server.
4. Провести чек до статуса `ReadyForPayment`.
5. В CashDesk Desktop выбрать способ оплаты `Карта`.
6. Нажать `Добавить оплату`.
7. Откроется Stripe Checkout.
8. Для проверки использовать тестовую карту из документации Stripe, CVC любой, дата любая будущая.
9. После успешной тестовой оплаты Desktop опросит сервер и добавит оплату к чеку.

API:

- `POST /api/cash/receipts/{localReceiptId}/payments/card/create` - создать Stripe Checkout Session и получить `checkoutUrl`.
- `GET /api/cash/payments/{paymentId}/status` - проверить статус платежа и при `Succeeded` добавить оплату в локальный чек.
