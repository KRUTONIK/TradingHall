# LoyaltyDesktop

> Настройка desktop-клиента для второго устройства описана в `../DEPLOYMENT_LOCAL_NETWORK.md`.

Desktop-клиент модуля лояльности для кассира или менеджера торгового зала.

## Состав решения

- `LoyaltyDesktop.Core` — клиентская бизнес-логика и контракты, разложенные по функциональным зонам:
  - `Auth` — вход, сессия, хранение токена и права ролей;
  - `Customers` — карточка клиента, регистрация, история и ручные операции;
  - `Purchases` — входящие покупки, расчёт, подтверждение и откат;
  - `Offers` — персональные предложения и купоны;
  - `Reports` — отчёты менеджера;
  - `ReferenceData` — справочники товаров и категорий;
  - `Devices` — контракты клиентского дисплея и печати;
  - `ApiClients`, `Http`, `Validation`, `Configuration` — инфраструктура desktop-клиента.
- `LoyaltyDesktop.App` — Windows Forms UI и внешние адаптеры:
  - `Forms/Auth`, `Forms/Customers`, `Forms/Purchases`, `Forms/Offers`, `Forms/Shell`, `Forms/Shared` — формы по сценариям;
  - `Devices` — реализации адаптеров печати и дисплея;
  - `Messaging` — подписка на входящие чеки и публикация расчётов.

## Основные возможности

- вход кассира;
- регистрация и поиск клиента;
- просмотр баланса и истории операций;
- ручные операции менеджера;
- просмотр и управление предложениями;
- приём чеков на расчёт через очередь;
- печать купонов через адаптер;
- вывод статуса на клиентский дисплей через адаптер.

## Запуск

```cmd
cd LoyaltyDesktop
dotnet build LoyaltyDesktop.slnx
dotnet run --project LoyaltyDesktop.App\LoyaltyDesktop.App.csproj
```

## Тесты

Тесты находятся в `..\TradingHallTests\LoyaltyDesktop`.
