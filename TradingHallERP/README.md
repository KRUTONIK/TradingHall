# TradingHallERP

> Общий запуск стенда в локальной сети описан в `../DEPLOYMENT_LOCAL_NETWORK.md`.

ERP-шлюз торгового зала. Это серверный модуль, через который проходят кассовые операции и интеграция с модулем лояльности.

## Состав решения

- `TradingHallERP.Api` — REST API для кассовых серверов, desktop-клиентов и внутренних интеграций.
- `TradingHallERP.Application` — сценарии авторизации кассира, регистрации рабочих мест и workflow продаж.
- `TradingHallERP.Domain` — сущности ERP: товары, категории, кассиры, чеки, рабочие места, состояния workflow.
- `TradingHallERP.Infrastructure` — PostgreSQL, RabbitMQ, сидирование справочников и технические адаптеры.

## Основные возможности

- авторизация кассира;
- справочник товаров и категорий;
- регистрация и привязка рабочих мест;
- расчёт, подтверждение и откат чеков через модуль лояльности;
- приём чеков от кассового сервера;
- публикация событий для кассового и loyalty desktop через RabbitMQ.

## Запуск

```cmd
cd TradingHallERP
dotnet build TradingHallERP.slnx
dotnet run --project TradingHallERP.Api\TradingHallERP.Api.csproj
```

Для запуска всего стенда используйте корневой `docker-compose.yml` или `start-all.cmd`.

## Docker

```cmd
docker build -t tradinghall-erp -f TradingHallERP.Api\Dockerfile ..
```

## Тесты

Тесты находятся в `..\TradingHallTests\TradingHallERP` и в cross-module сценариях `..\TradingHallTests\CrossModule`.
