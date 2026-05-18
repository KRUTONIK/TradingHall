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
- отправка чека и накладной в очередь Windows-принтера;
- получение веса товара из внешнего Python-симулятора весов;
- отправка электронного чека;
- просмотр синхронизации и административной истории.

## Печать

Печать работает через стандартный механизм Windows `System.Drawing.Printing.PrintDocument`.
Если принтер в настройках не выбран, используется принтер Windows по умолчанию.

В клиенте есть кнопка `Принтер` в верхней панели:

- можно выбрать установленный принтер;
- можно оставить принтер Windows по умолчанию;
- можно проверить доступность очереди печати;
- настройки сохраняются в локальный файл `printer-settings.json` рядом с приложением.

Для проверки без физического принтера удобно выбрать `Microsoft Print to PDF`.
После завершения продажи нажмите `Печать чека` или `Товарная накладная` — задание должно появиться в очереди выбранного принтера.

## Весы

В production-сценарии вес не генерируется внутри C#. CashDesk Desktop обращается к внешнему HTTP-симулятору весов.

Запуск симулятора:

```cmd
cd ..\scale-simulator
pip install -r requirements.txt
python scale_simulator.py
```

Проверка:

```cmd
curl http://localhost:8090/api/scale/status
curl http://localhost:8090/api/scale/weight
```

Настройки находятся в `CashDeskDesktop.App\appsettings.json` или `appsettings.local.json`:

```json
{
  "Scale": {
    "Enabled": true,
    "BaseUrl": "http://localhost:8090",
    "TimeoutSeconds": 5
  }
}
```

Если весы запущены на другом устройстве, замените `BaseUrl` на адрес этого устройства, например `http://192.168.1.20:8090`.
Если при добавлении весового товара появляется сообщение `Весы недоступны`, проверьте, что запущен `scale_simulator.py` и адрес указан правильно.

## Запуск

```cmd
cd CashDeskDesktop
dotnet build CashDeskDesktop.slnx
dotnet run --project CashDeskDesktop.App\CashDeskDesktop.App.csproj
```

## Тесты

Тесты находятся в `..\TradingHallTests\CashDeskDesktop`.
## Штрихкоды

Ручной ввод ID товара и штрихкода убран из основного сценария кассира. Товар добавляется через кнопку `Распознать штрихкод с фото`.

Порядок работы:

1. Кассир выбирает изображение штрихкода.
2. CashDesk Desktop отправляет файл в Python-сервис `barcode-scanner`.
3. Сервис возвращает цифры штрихкода.
4. CashDesk Server ищет товар в ERP по `GET /api/products/by-barcode/{barcode}`.
5. Касса спрашивает `Нужно взвесить товар?`.
6. Если выбрать `Нет`, товар добавляется с количеством `1`.
7. Если выбрать `Да`, открывается форма весов и количество берётся из `scale-simulator`.

Запуск barcode-scanner:

```cmd
cd ..\barcode-scanner
pip install -r requirements.txt
python barcode_scanner.py
```

Проверка:

```cmd
curl http://localhost:8091/api/barcode/status
python generate_barcode.py 100000000001
curl -X POST http://localhost:8091/api/barcode/recognize -F "file=@generated/barcode_100000000001.png"
```

Настройки:

```json
{
  "BarcodeScanner": {
    "Enabled": true,
    "BaseUrl": "http://localhost:8091",
    "TimeoutSeconds": 10
  }
}
```

## Оплата картой

Оплата картой теперь идёт через Stripe Checkout в Test Mode, а не через локальную заглушку.

Сценарий:

1. Открыть форму оплаты.
2. Выбрать способ `Карта`.
3. Нажать `Добавить оплату`.
4. Приложение попросит CashDesk Server создать Stripe Checkout Session и откроет `checkoutUrl` в браузере.
5. После тестовой оплаты форма будет опрашивать сервер каждые 2 секунды.
6. Когда Stripe вернёт статус `paid`, CashDesk Server добавит оплату к чеку.

Если сервер пишет `Эквайринг Stripe не настроен`, нужно заполнить `STRIPE_SECRET_KEY` тестовым ключом `sk_test_...`, включить `STRIPE_ENABLED=true` и перезапустить CashDesk Server.
