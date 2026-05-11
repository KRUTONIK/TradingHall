# LoyaltySmsService

Заглушка SMS-сервиса для модуля лояльности. Сервис принимает запросы на отправку кодов и уведомлений, хранит историю сообщений в памяти и используется для демонстрации полного контура входа по SMS.

## Состав решения

- `LoyaltySmsService.Api` — REST API SMS-заглушки.

## Основные возможности

- отправка SMS-кода;
- отправка текстового SMS-уведомления;
- просмотр истории отправленных сообщений;
- очистка истории;
- health endpoints.

## Запуск

```cmd
cd LoyaltySmsService
dotnet build LoyaltySmsService.slnx
dotnet run --project LoyaltySmsService.Api\LoyaltySmsService.Api.csproj
```

## Docker

```cmd
docker build -t loyalty-sms-service -f LoyaltySmsService.Api\Dockerfile ..
```

## Тесты

Тесты находятся в `..\TradingHallTests\LoyaltySmsService`.
