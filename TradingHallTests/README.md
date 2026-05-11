# TradingHallTests

Единое решение с автоматическими тестами для всех модулей торгового зала.

## Структура

- `TradingHallERP` — unit и integration тесты ERP-шлюза.
- `LoyaltyServer` — unit и integration тесты сервера лояльности.
- `LoyaltyDesktop` — unit и integration тесты desktop-клиента лояльности.
- `LoyaltySmsService` — unit и integration тесты SMS-заглушки.
- `CashDeskServer` — unit и integration тесты кассового сервера.
- `CashDeskDesktop` — unit и integration тесты desktop-клиента кассы.
- `CashDeskEmailService` — unit и integration тесты email-заглушки.
- `CrossModule` — сквозные сценарии ERP + Loyalty и общие архитектурные проверки.

## Запуск

```cmd
cd TradingHallTests
dotnet test TradingHallTests.slnx
```

Из корня репозитория можно использовать:

```cmd
run-all-tests.cmd
```

Тесты разделены на unit и integration по каждому решению, чтобы отдельно проверять бизнес-логику, API-контракты, persistence-сценарии и сквозной workflow.
