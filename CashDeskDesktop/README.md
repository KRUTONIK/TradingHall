# CashDeskDesktop

> Настройка desktop-клиента для второго устройства описана в `../DEPLOYMENT_LOCAL_NETWORK.md`.

Desktop-клиент кассового модуля для работы с локальным кассовым сервером.

## Состав решения

- `CashDeskDesktop.App` — Windows Forms UI, API-клиенты к `CashDeskServer`, формы продажи, оплаты, фискализации, накладной и электронного чека.

## Основные возможности

- вход кассира;
- привязка рабочего места;
- открытие и закрытие смены;
- создание и редактирование чека;
- расчёт, оплата, подтверждение и отмена;
- печать представления чека и накладной;
- отправка электронного чека;
- просмотр синхронизации и административной истории.

## Запуск

```cmd
cd CashDeskDesktop
dotnet build CashDeskDesktop.slnx
dotnet run --project CashDeskDesktop.App\CashDeskDesktop.App.csproj
```

## Тесты

Тесты находятся в `..\TradingHallTests\CashDeskDesktop`.
