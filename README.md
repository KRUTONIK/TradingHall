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

## Тестовая оплата Stripe

Оплата картой в CashDesk идёт через Stripe Checkout в Test Mode. Реальные деньги не списываются.

В локальном `.env` нужно заполнить:

```env
STRIPE_ENABLED=true
STRIPE_SECRET_KEY=
STRIPE_CURRENCY=rub
STRIPE_SUCCESS_URL=http://localhost:8083/api/payments/stripe/success?session_id={CHECKOUT_SESSION_ID}
STRIPE_CANCEL_URL=http://localhost:8083/api/payments/stripe/cancel?session_id={CHECKOUT_SESSION_ID}
```

`STRIPE_SECRET_KEY` берётся в Stripe Dashboard в test mode и начинается с `sk_test_`. Ключ не хранится в коде и не коммитится.

Проверка: провести чек в CashDesk Desktop, выбрать `Карта`, нажать `Добавить оплату`, пройти Stripe Checkout тестовой картой, вернуться в кассу и дождаться сообщения `Оплата картой прошла успешно`.
