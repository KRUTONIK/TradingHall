# Python Scale Simulator

Простая имитация весов для CashDesk Desktop. Программа поднимает HTTP-сервер и отдаёт случайный вес от `0.100` до `5.000` кг.

## Запуск

```cmd
cd scale-simulator
pip install -r requirements.txt
python scale_simulator.py
```

По умолчанию сервер работает на порту `8090`.

## Проверка

Статус весов:

```cmd
curl http://localhost:8090/api/scale/status
```

Получить вес:

```cmd
curl http://localhost:8090/api/scale/weight
```

Пример ответа:

```json
{
  "success": true,
  "weight": 1.245,
  "unit": "kg",
  "deviceName": "Python Scale Simulator",
  "createdAt": "2026-05-18T12:00:00Z"
}
```

Если CashDesk Desktop запускается на другом устройстве, в настройках клиента нужно указать адрес устройства с весами:

```json
{
  "Scale": {
    "Enabled": true,
    "BaseUrl": "http://IP_УСТРОЙСТВА_С_ВЕСАМИ:8090",
    "TimeoutSeconds": 5
  }
}
```
