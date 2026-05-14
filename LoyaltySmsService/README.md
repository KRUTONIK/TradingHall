# LoyaltySmsService

> Общий запуск стенда в локальной сети описан в `../DEPLOYMENT_LOCAL_NETWORK.md`.

SMS-сервис для модуля лояльности. Сервис принимает REST-запросы на отправку кодов и уведомлений, передаёт их провайдеру, подключенному через DI в `Program.cs`, и хранит историю отправок в памяти для диагностики и тестов.

## Состав решения

- `LoyaltySmsService.Api` — REST API, контроллеры, модели запросов/ответов, простая история отправок и ручная DI-регистрация активного провайдера.
- `LoyaltySmsService.Abstractions` — общий минимальный контракт `ISmsProvider`, чтобы проекты реализаций не зависели от API.
- `LoyaltySmsService.SmsRu` — отдельный проект реализации отправки через SMS.ru. Его настройки лежат внутри этого проекта.
- `LoyaltySmsService.InMemoryDebug` — отдельный проект debug-реализации, которая сохраняет отправленные сообщения в памяти и показывает их в браузере.

## Выбор реализации

Активный провайдер выбирается вручную в `LoyaltySmsService.Api/Program.cs`, а не через `appsettings.json` API-проекта.

По умолчанию подключен debug-провайдер:

```csharp
builder.Services.AddSingleton<InMemoryDebugSmsStore>();
builder.Services.AddSingleton<ISmsProvider, InMemoryDebugSmsProvider>();
```

Для SMS.ru замените регистрацию debug-провайдера на:

```csharp
builder.Services.AddSingleton<ISmsProvider>(_ =>
    SmsRuSmsProvider.FromSettingsFile(new HttpClient()));
```

## InMemoryDebug

`InMemoryDebugSmsProvider` не отправляет реальные SMS. Он сохраняет сообщение в in-memory коллекцию:

- id debug-отправки;
- телефон;
- тип сообщения;
- текст сообщения;
- дату отправки.

Посмотреть сообщения через браузер:

```text
/debug/sms
```

JSON-версия, сгруппированная по номеру телефона и типу сообщения:

```text
/debug/sms/json
```

Очистить debug-сообщения:

```text
DELETE /debug/sms
```

Тип `code` отображается как `Коды`, тип `offer` — как `Предложения`.

## SMS.ru

Настройки SMS.ru находятся в проекте реализации:

```text
LoyaltySmsService.SmsRu/smsru.appsettings.json
```

Пример:

```json
{
  "ApiId": "ваш_api_id",
  "TestMode": true,
  "BaseUrl": "https://sms.ru",
  "Sender": null
}
```

Поля:

- `ApiId` — ваш ключ SMS.ru;
- `TestMode` — если `true`, в SMS.ru уходит параметр `test=1`, реальная SMS не отправляется;
- `BaseUrl` — адрес SMS.ru, обычно `https://sms.ru`;
- `Sender` — имя отправителя, если оно согласовано в SMS.ru; иначе можно оставить `null`.

Для реальной отправки поставьте:

```json
"TestMode": false
```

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
