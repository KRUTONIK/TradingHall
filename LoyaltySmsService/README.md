# LoyaltySmsService

> Общий запуск стенда в локальной сети описан в `../DEPLOYMENT_LOCAL_NETWORK.md`.

SMS-сервис для модуля лояльности. Сервис принимает REST-запросы на отправку кодов и уведомлений, передаёт их провайдеру, подключенному через DI в `Program.cs`, и хранит историю отправок в памяти для диагностики и тестов.

## Состав решения

- `LoyaltySmsService.Api` — REST API, контроллеры, модели запросов/ответов, простая история отправок и ручная DI-регистрация активного провайдера.
- `LoyaltySmsService.Abstractions` — общий минимальный контракт `ISmsProvider`, чтобы проекты реализаций не зависели от API.
- `LoyaltySmsService.TextBee` — отдельный проект реализации отправки через TextBee Android SMS Gateway. Его настройки лежат внутри этого проекта.
- `LoyaltySmsService.InMemoryDebug` — отдельный проект debug-реализации, которая сохраняет отправленные сообщения в памяти и показывает их в браузере.

## Выбор реализации

Активный провайдер выбирается вручную в `LoyaltySmsService.Api/Program.cs`, а не через `appsettings.json` API-проекта.

По умолчанию подключен debug-провайдер:

```csharp
builder.Services.AddSingleton<InMemoryDebugSmsStore>();
builder.Services.AddSingleton<ISmsProvider, InMemoryDebugSmsProvider>();
```

Для реальной отправки через TextBee замените регистрацию debug-провайдера на:

```csharp
builder.Services.AddSingleton<ISmsProvider>(_ =>
    TextBeeSmsProvider.FromSettingsFile(new HttpClient()));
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

## TextBee

TextBee превращает Android-телефон в SMS-шлюз. Провайдер отправляет JSON-запрос:

```http
POST https://api.textbee.dev/api/v1/gateway/devices/{DEVICE_ID}/send-sms
x-api-key: {API_KEY}
Content-Type: application/json
```

Тело запроса:

```json
{
  "recipients": ["+79990001122"],
  "message": "[login] код 123456"
}
```

Настройки TextBee находятся в проекте реализации:

```text
LoyaltySmsService.TextBee/textbee.appsettings.json
```

Пример:

```json
{
  "ApiKey": "ваш_api_key",
  "DeviceId": "id_устройства_из_dashboard",
  "BaseUrl": "https://api.textbee.dev",
  "SimSubscriptionId": null
}
```

Поля:

- `ApiKey` — ключ TextBee из dashboard;
- `DeviceId` — идентификатор зарегистрированного Android-устройства;
- `BaseUrl` — адрес API TextBee, обычно `https://api.textbee.dev`; для self-hosted можно указать свой URL;
- `SimSubscriptionId` — опциональный номер SIM на телефонах с несколькими SIM.

Номер телефона перед отправкой приводится к E.164: пробелы, скобки и дефисы удаляются, российский номер с `8` преобразуется в `+7...`.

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
