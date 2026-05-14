# LoyaltyServer

> Общий запуск стенда в локальной сети описан в `../DEPLOYMENT_LOCAL_NETWORK.md`.

Сервер модуля лояльности и скидок. Клиенты лояльности обращаются сюда, а внешние справочники и кассовые операции проходят через ERP-шлюз.

## Состав решения

- `LoyaltyServer.Api` — REST API для desktop, мобильного клиента, администрирования и интеграции.
- `LoyaltyServer.Application` — бизнес-сценарии клиентов, бонусов, предложений, отчётов и desktop gateway.
- `LoyaltyServer.Domain` — клиенты, бонусные операции, покупки, предложения, SMS challenge и аудит.
- `LoyaltyServer.Infrastructure` — PostgreSQL, RabbitMQ, JWT, HTTP-клиенты к ERP и SMS-сервису.

## Основные возможности

- вход клиента по SMS-коду;
- вход кассира через ERP;
- регистрация и восстановление клиента для desktop-сценариев;
- начисление и списание бонусов;
- персональные предложения и купоны;
- отчёты и ручная корректировка баланса для менеджера;
- gateway endpoint-ы для `LoyaltyDesktop`, чтобы desktop не ходил напрямую в ERP;
- DTO предложений с текстовыми названиями товаров и категорий для мобильного клиента.

## Запуск

```cmd
cd LoyaltyServer
dotnet build LoyaltyServer.slnx
dotnet run --project LoyaltyServer.Api\LoyaltyServer.Api.csproj
```

## Docker

```cmd
docker build -t loyalty-server -f LoyaltyServer.Api\Dockerfile ..
```

## Тесты

Тесты находятся в `..\TradingHallTests\LoyaltyServer` и в cross-module сценариях `..\TradingHallTests\CrossModule`.
