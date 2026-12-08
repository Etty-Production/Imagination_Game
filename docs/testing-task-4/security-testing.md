# Базовые проверки безопасности Rider Online

## 1. Доступ в авторизованную зону без авторизации

| Проверка | Ожидание | Факт |
|---|---|---|
| GET `/` без cookie | Публичный лендинг без игрового экрана | 200, `auth-screen`, `game-canvas` отсутствует |
| POST `/GameHub/negotiate?negotiateVersion=1` без cookie | 401 | 401, `connectionToken` отсутствует |
| WebSocket `/GameHub` без cookie | Соединение отклоняется | [Authorize] на `GameHub`, UI-тест фиксирует 401 negotiate |
| GET `/Home/Privacy` | Публичная страница | 200, персональных данных нет |

Отдельной защищённой MVC-зоны с чужими данными в приложении нет. Игровой
экран отделён аутентификацией SignalR; анонимный пользователь видит только
лендинг.

## 2. Подмена идентификатора и IDOR

В приложении нет REST-маршрутов вида `/api/users/{id}` или
`/api/rooms/{id}`, которые возвращали бы данные пользователя. Маршрут
`{controller}/{action}/{id?}` объявлен в `Program.cs`, но действия
`HomeController` не принимают `id` и не используют его для выборки.
Классический IDOR через `id=123 → id=124` неприменим.

Проверены доступные поверхности подмены:

| Проверка | Ожидание | Факт |
|---|---|---|
| `POST /GameHub/negotiate?userId=spoofed-user` с cookie пользователя A | Сервер не доверяет query-параметру | 200, в ответе нет `spoofed-user`, `userName`, `userId`; есть только служебный `connectionId` и `connectionToken` |
| `SendMousePosition("spoofed-user", 12, 34)` из SignalR-соединения пользователя A | Сервер берёт имя из `Context.User`, а не из аргумента | Broadcast `ReceiveMousePosition` содержит имя пользователя A, координаты 12 и 34; `spoofed-user` отсутствует |
| `JoinRoom(roomId)` | Комнаты не приватны | Вход разрешён в любую незаполненную комнату; это игровое правило, а не утечка данных |
| `returnUrl=https://evil.example/steal` при входе | Внешний редирект запрещён | `Location: /`, внешний хост не используется |

Проверка подмены `userId` выполнена в
`SecurityUiTests.IdentitySpoofing_IsIgnoredByLegacySignalRHub`; negotiate
проверен в `SecurityUiTests.AuthenticatedHubNegotiation_IgnoresSpoofedUserIdentifier`
и в Postman-запросе `05.02`.

## 3. Сообщения об ошибках

| Проверка | Ожидание | Факт |
|---|---|---|
| GET `/Home/Error` | Общая страница с Request ID | 200, есть Request ID, нет stack trace, SQL и путей |
| GET `/api/unknown-...` | 404 без деталей | 404, тело 99 байт, нет `Npgsql`, `SqlException`, `at Test_LR1` |
| POST входа с неверным паролем | Общее сообщение | «Неверное имя или пароль», без признака существования пользователя |
| POST входа без antiforgery | 400 без деталей | 400, тело без stack trace и SQL |
| POST `/GameHub/negotiate` без cookie | 401 без деталей | 401, без `connectionToken` и SQL |

Стек, SQL и пути к файлам не попадают в HTML-ответы. В Development
`/Home/Error` показывает общий текст о режиме разработки, но не исключение.

## 4. Логирование

В ходе проверки в лог приложения попадали:

- регистрация пользователя;
- успешный вход;
- неудачная попытка входа;
- выход из системы;
- вход и выход игрока из комнаты;
- подключение клиента к SignalR-группе;
- ошибки БД и фонового сохранения с backoff.

Фрагмент лога: `evidence/security/log-excerpt.txt`.

После проверки в `RegistrationController` добавлены информационные и
предупреждающие записи для регистрации, входа, неудачного входа и выхода.
Пароли и токены в лог не пишутся.

Наблюдение: в Development EF Core пишет SQL-команды на уровне Information.
Параметры маскируются как `?`, но для production рекомендуется поднять
минимальный уровень `Microsoft.EntityFrameworkCore.Database.Command` до
`Warning`.

## 5. Cookie и antiforgery

- Cookie Identity имеет `HttpOnly`.
- POST без antiforgery-токена возвращает 400.
- Внешний `returnUrl` не используется.
- Выход выполняется POST-запросом с antiforgery-токеном.

## 6. Результаты

| Область | Статус |
|---|---|
| Доступ без авторизации | PASS |
| Подмена `userId` в SignalR | PASS |
| IDOR через REST `id` | N/A: подходящих ручек нет |
| Внешний `returnUrl` | PASS |
| Утечки stack trace/SQL/путей | PASS |
| Логирование основных операций | PASS после доработки |
| Rate limiting в `GameHub` | OPEN, зарегистрировано как ISSUE-003 |
| SQL-логи EF Core в Development | Ограничение стенда, рекомендация для production |

## 7. Найденные и устранённые дефекты

- `T4-001`: перекрытие панели скорости и сенсорных кнопок на ширине до
  760 px. Исправлено в `wwwroot/css/game.css`, добавлен регрессионный тест.
- `T4-002`: после выхода SignalR иногда завершал negotiate с 401 и писал
  ошибку в консоль. Исправлено остановкой соединения перед уходом со страницы.
- `T4-003`: отсутствовали записи об успешной регистрации, входе, неудачном
  входе и выходе. Добавлено в `RegistrationController`.
