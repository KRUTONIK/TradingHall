# CashDeskEmailService

> Общий запуск стенда в локальной сети описан в `../DEPLOYMENT_LOCAL_NETWORK.md`.

Заглушка email-сервиса для электронных чеков кассового модуля.

## Состав решения

- `CashDeskEmailService.Api` — REST API для отправки, просмотра и хранения электронных чеков в памяти.

## Основные возможности

- отправка электронного чека;
- валидация email, текста и суммы чека;
- просмотр одного сообщения;
- просмотр истории сообщений;
- имитация ошибки отправки для тестов;
- health endpoints.

## Запуск

```cmd
cd CashDeskEmailService
dotnet build CashDeskEmailService.slnx
dotnet run --project CashDeskEmailService.Api\CashDeskEmailService.Api.csproj
```

## Docker

```cmd
docker build -t cashdesk-email-service -f CashDeskEmailService.Api\Dockerfile ..
```

## Gmail SMTP

Для Gmail используйте STARTTLS на порту 587:

```env
EMAIL_ENABLED=true
EMAIL_SMTP_HOST=smtp.gmail.com
EMAIL_SMTP_PORT=587
EMAIL_SECURE_SOCKET_OPTION=StartTls
EMAIL_USERNAME=адрес@gmail.com
EMAIL_PASSWORD=пароль_приложения
EMAIL_FROM_EMAIL=адрес@gmail.com
EMAIL_FROM_NAME=CashDesk
EMAIL_TIMEOUT_SECONDS=15
```

`EMAIL_SMTP_HOST` должен быть без протокола: `smtp.gmail.com`, не `smtp://smtp.gmail.com` и не `https://smtp.gmail.com`.

Для Gmail нужен пароль приложения, а не обычный пароль от аккаунта.

## Тесты

Тесты находятся в `..\TradingHallTests\CashDeskEmailService`.
