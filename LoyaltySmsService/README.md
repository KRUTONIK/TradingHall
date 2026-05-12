# LoyaltySmsService

SMS-сервис для модуля лояльности. Сервис принимает REST-запросы на отправку кодов и уведомлений, передаёт их провайдеру, подключенному через DI в `Program.cs`, и хранит историю отправок в памяти для диагностики и тестов.

## Состав решения

- `LoyaltySmsService.Api` — REST API, контроллеры, модели запросов/ответов, простая история отправок и ручная DI-регистрация активного провайдера.
- `LoyaltySmsService.Abstractions` — общий минимальный контракт `ISmsProvider`, чтобы проекты реализаций не зависели от API.
- `LoyaltySmsService.SmsRu` — отдельный проект реализации отправки через SMS.ru.
- `LoyaltySmsService.Ntfy` — отдельный проект бесплатной реализации через ntfy. Это не SMS по мобильной сети, а push/web-уведомление для разработки и демонстрации.

## Переключение реализации

Выбор активной реализации выполняется вручную в `LoyaltySmsService.Api/Program.cs`.

По умолчанию включен ntfy в dry-run режиме:

```csharp
builder.Services.AddSingleton<ISmsProvider>(_ =>
    new NtfySmsProvider(
        new HttpClient(),
        topic: "tradinghall-loyalty-dev",
        dryRun: true));
```

Чтобы переключиться на SMS.ru, замените регистрацию выше на регистрацию SMS.ru:

```csharp
builder.Services.AddSingleton<ISmsProvider>(_ =>
    new SmsRuSmsProvider(
        new HttpClient(),
        apiId: Environment.GetEnvironmentVariable("SMSRU_API_ID") ?? string.Empty,
        testMode: true,
        sender: Environment.GetEnvironmentVariable("SMSRU_SENDER")));
```

Для реальной отправки через SMS.ru задайте `SMSRU_API_ID` и поставьте `testMode: false`.

## Запуск

```cmd
cd LoyaltySmsService
dotnet build LoyaltySmsService.slnx
dotnet run --project LoyaltySmsService.Api\LoyaltySmsService.Api.csproj
```

## Docker

```cmd
docker build -t loyalty-sms-service -f LoyaltySmsService.Api\Dockerfile .
```

## Тесты

Тесты находятся в `..\TradingHallTests\LoyaltySmsService`.
