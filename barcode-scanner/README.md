# Python Barcode Scanner

Сервис распознаёт штрихкод по фотографии или PNG-файлу. Это не сканирование с камеры в реальном времени: кассир выбирает готовое изображение, CashDesk Desktop отправляет файл в HTTP API, а сервис возвращает цифры штрихкода.

## Зависимости

```cmd
cd barcode-scanner
pip install -r requirements.txt
```

`pyzbar` требует установленный `zbar`.

- Windows: установите ZBar и убедитесь, что DLL доступна в `PATH`.
- Linux: `sudo apt install libzbar0`.

## Запуск

```cmd
python barcode_scanner.py
```

Или так:

```cmd
uvicorn barcode_scanner:app --host 0.0.0.0 --port 8091
```

Адрес статуса:

```cmd
curl http://localhost:8091/api/barcode/status
```

## Генерация тестового штрихкода

Code128:

```cmd
python generate_barcode.py 100000000001
```

EAN-13:

```cmd
python generate_barcode.py 460123456789 --type ean13
```

Для EAN-13 обычно задают 12 исходных цифр, а контрольную цифру библиотека добавляет сама.

Файл появится в папке:

```text
generated/barcode_100000000001.png
```

## Распознавание через curl

```cmd
curl -X POST http://localhost:8091/api/barcode/recognize -F "file=@generated/barcode_100000000001.png"
```

Успешный ответ:

```json
{
  "success": true,
  "barcode": "100000000001",
  "format": "CODE128",
  "message": "Штрихкод распознан"
}
```

## Тестовые товары ERP

В ERP seed добавлены штрихкоды:

- `100000000001` — Молоко 3.2%
- `100000000002` — Хлеб
- `100000000003` — Сыр
- `100000000004` — Круассан

CashDesk Desktop после распознавания отправляет barcode в CashDesk Server, а сервер ищет товар в ERP через `GET /api/products/by-barcode/{barcode}`.
