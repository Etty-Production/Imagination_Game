# API-тестирование в Postman

## Артефакты

| Файл | Назначение |
|---|---|
| `tests/postman/RiderOnline.Task4.postman_collection.json` | Коллекция из 28 запросов и 73 проверок |
| `tests/postman/RiderOnline.Task4.postman_environment.json` | Локальный стенд `https://127.0.0.1:7001` |
| `tests/postman/README.md` | Команда запуска и ограничения |
| `docs/testing-task-4/evidence/api/newman-report.html` | HTML-отчёт Newman |
| `docs/testing-task-4/evidence/api/newman-report.json` | Машиночитаемый отчёт |
| `docs/testing-task-4/evidence/api/newman-cli.txt` | Вывод консольного запуска |

## Покрытые сценарии

| Папка | Запросы | Что проверяется |
|---|---:|---|
| 01 Public pages | 6 | Лендинг, вход, регистрация, Privacy, favicon, 404 |
| 02 Negative authentication | 3 | Вход без antiforgery, несуществующий пользователь, negotiate без cookie |
| 03 Registration chain | 6 | Уникальный пользователь, авторизованная главная, negotiate, выход, закрытие сессии |
| 04 Login chain and open redirect | 8 | Повторный вход, редирект авторизованного пользователя, внешний `returnUrl` |
| 05 Security probes | 3 | Страница ошибки, подмена `userId`, неизвестный API |
| 06 Cleanup | 2 | Обновление antiforgery-токена и выход |
| **Итого** | **28** | |

## Связывание запросов

1. GET страницы входа сохраняет antiforgery-токен в переменную `loginToken`.
2. GET страницы регистрации сохраняет `registerToken`.
3. POST регистрации создаёт пользователя `qa4_<runId>` и устанавливает cookie
   Identity.
4. GET главной извлекает `logoutToken` из формы выхода.
5. POST `/GameHub/negotiate` сохраняет `connectionToken` из JSON.
6. POST выхода использует `logoutToken`; после него GET главной проверяет
   возврат анонимного лендинга.
7. Повторный вход использует те же `qaName` и `qaPassword`, затем проверяется
   авторизованная главная и negotiate.
8. Внешний `returnUrl=https://evil.example/steal` не попадает в `Location`.

Приложение использует cookie-аутентификацию Identity, а не bearer/JWT.
Поэтому цепочка построена на cookie и antiforgery-токенах; `connectionToken`
SignalR сохраняется отдельно для проверки negotiate.

Пароль и имя пользователя задаются переменными коллекции; каждый запуск
создаёт нового пользователя. Cookie и antiforgery-токены передаются между
запросами автоматически.

## Результат запуска

```text
iterations:        1
requests:          28
test-scripts:      28
prerequest-scripts: 28
assertions:        73
failed assertions: 0
duration:          около 3 с
```

Запуск: Newman 6.2.3, Node.js 26.14.0, флаг `--insecure` из-за локального
самоподписанного сертификата. В Postman аналогично отключается
`SSL certificate verification`.

## Позитивные проверки

- Код 200 для лендинга, входа, регистрации, Privacy, favicon и страницы ошибки.
- Код 302 для успешной регистрации, входа и выхода; `Location` указывает на `/`.
- JSON negotiate содержит `connectionToken` и непустой `availableTransports`.
- HTML авторизованной главной содержит `game-canvas`, `btn-rooms` и имя
  пользователя.
- Favicon отдаётся с `Content-Type: image/x-icon` и ненулевым размером.

## Негативные проверки

- POST входа без antiforgery возвращает 400.
- POST входа с несуществующим пользователем возвращает 200 и общее сообщение
  «Неверное имя или пароль» без признака существования аккаунта.
- POST `/GameHub/negotiate` без cookie возвращает 401 и не содержит
  `connectionToken`.
- GET неизвестного API и неизвестной страницы возвращает 404.
- Внешний `returnUrl` игнорируется.
- В ответах 400/404 и на странице `/Home/Error` нет `Npgsql`, `SqlException`,
  stack trace и локальных путей.

## Ограничения

- Postman проверяет HTTP-часть и negotiate SignalR. WebSocket-сообщения
  `JoinRoom`, `SendInput`, `Snapshot` и `RoomList` в коллекцию не входят:
  они проверены UI-тестами и модульными тестами `Test_LR1.Tests`.
- В приложении нет REST-ресурсов с идентификаторами пользователей. Проверка
  IDOR ограничена подменой `userId` в SignalR и внешним `returnUrl`; подробнее
  в [security-testing.md](security-testing.md).
- Для запуска нужны Node.js, Newman и `newman-reporter-htmlextra`.
