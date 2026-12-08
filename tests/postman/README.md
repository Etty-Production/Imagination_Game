# Postman-коллекция задания 4

Коллекция `RiderOnline.Task4.postman_collection.json` проверяет HTTP-сценарии
Rider Online: публичные страницы, регистрацию, вход и выход, antiforgery,
SignalR negotiate, негативные запросы, открытый редирект, 404 и отсутствие
утечек в сообщениях об ошибках.

## Состав

| Папка | Проверки |
|---|---|
| 01 Public pages | Лендинг, вход, регистрация, Privacy, favicon, неизвестный путь |
| 02 Negative authentication | Вход без antiforgery, несуществующий пользователь, negotiate без авторизации |
| 03 Registration chain | Регистрация, авторизованная главная, negotiate, выход, проверка закрытия сессии |
| 04 Login chain and open redirect | Вход по сохранённому паролю, редирект авторизованного пользователя, внешний `returnUrl` |
| 05 Security probes | Страница ошибки, подмена `userId` в negotiate, неизвестный API |
| 06 Cleanup | Закрытие тестовой сессии |

Коллекция создаёт уникального пользователя `qa4_<runId>` при каждом запуске.
Пароль задаётся в переменной `qaPassword`. Antiforgery-токены и cookie
передаются между запросами автоматически, `connectionToken` сохраняется после
успешного negotiate.

## Запуск

Стенд: `https://127.0.0.1:7001`, приложение запущено, PostgreSQL доступен.
Сертификат локальный самоподписанный, поэтому в Postman отключается
`SSL certificate verification`, а Newman запускается с `--insecure`.

```powershell
newman run tests/postman/RiderOnline.Task4.postman_collection.json `
  -e tests/postman/RiderOnline.Task4.postman_environment.json `
  --insecure `
  --reporters cli,json,htmlextra `
  --reporter-json-export docs/testing-task-4/evidence/api/newman-report.json `
  --reporter-htmlextra-export docs/testing-task-4/evidence/api/newman-report.html
```

## Ограничения

- Коллекция проверяет REST/HTTP-часть и negotiate SignalR. Кадры WebSocket
  (`JoinRoom`, `SendInput`, `Snapshot`) в Postman не проверяются; они покрыты
  UI-тестами и модульными тестами `Test_LR1.Tests`.
- В приложении нет REST-ресурсов с идентификаторами пользователей, поэтому
  классический IDOR через `id=123 → id=124` неприменим. Проверяется подмена
  `userId` в SignalR и внешний `returnUrl`.
- Для запуска нужен Node.js с `newman` и `newman-reporter-htmlextra`.
