# Исправления архитектуры исходного проекта

Документ описывает слабые места исходной реализации и конкретные изменения,
которые были внесены. Игровая часть (`Game/`, `GameHub`, `game.js`) описана в
`GAME.md`. Здесь разобраны исправления исходного кода аккаунтов, SignalR-хаба,
фонового сохранения и конфигурации.


## 1. Падение всего приложения из-за недоступной БД

### Проблема

`PlayerFlushService` является `BackgroundService`. В исходном коде исключение
из `DeletePlayers` (например, `28P01: password authentication failed`) не
перехватывалось. По умолчанию `HostOptions.BackgroundServiceExceptionBehavior`
равен `StopHost`, поэтому падал весь процесс:

```
BackgroundService failed
The HostOptions.BackgroundServiceExceptionBehavior is configured to StopHost.
The IHost instance is stopping.
```

### Исправление

- В `PlayerFlushService` каждая итерация сохранения обёрнута в `try/catch`.
- Ошибки логируются, а сервис продолжает работать. Повтор выполняется с
  backoff 5 → 10 → 20 → 40 → 60 секунд, поэтому БД не получает лишние запросы
  при неверном пароле.
- В `Program.cs` дополнительно задано:
  ```csharp
  options.BackgroundServiceExceptionBehavior = BackgroundServiceExceptionBehavior.Ignore;
  ```
  как защита от любого другого непредвиденного сбоя фонового сервиса. Ошибки
  при этом не теряются: они пишутся в лог.

### Файлы

- `Services/PlayerFlushService.cs`
- `Program.cs`

### Результат

При неверной строке подключения приложение продолжает работать. Вход в систему
показывает понятное сообщение, а не роняет хост.


## 2. Неочищаемая очередь удалённых игроков

### Проблема

`PlayerService.GetPlayersToDelete()` возвращал `_deletedPlayers.ToImmutableArray()`,
но не удалял элементы из очереди. Каждый flush снова и снова удалял одни и те
же `UserId`, а очередь росла бесконечно.

### Исправление

- Очередь заменена на `HashSet<string> _pendingDeletes` под общим lock.
- `GetPlayersToDelete()` больше не удаляет элементы, а возвращает снимок
  ожидающих удаления.
- Добавлен `AcknowledgePlayerDeletes(ids)`: очередь очищается только после
  успешного удаления из БД.
- `GetPlayersToDelete()` исключает игроков, которые уже успели переподключиться
  (`_players.ContainsKey`).
- `AddPlayer()` при повторном подключении удаляет `UserId` из очереди удаления.

### Файлы

- `Services/IPlayerService.cs`
- `Services/PlayerService.cs`
- `Services/PlayerFlushService.cs`

### Результат

- Нет повторных `DELETE` одних и тех же записей.
- Если БД временно недоступна, удаление не теряется и повторяется позже.
- Переподключение игрока отменяет отложенное удаление.


## 3. Гонки при чтении и записи состояния игроков

### Проблема

`ConcurrentDictionary` защищал только операции над словарём, но не мутабельные
поля `Player`. `UpdatePlayerPosition` менял `Location_X/Location_Y` без
синхронизации, а `GetAllPlayers`/`GetPlayer` параллельно клонировали объект.
Возможны были частично обновлённые координаты и гонки чтения/записи.

### Исправление

- В `PlayerService` введён один `lock (_gate)` для доступа к словарю игроков,
  словарю соединений и очереди удалений.
- Все публичные методы возвращают клоны, а мутация выполняется только под lock.
- `ConcurrentDictionary` заменён на обычные `Dictionary`/`HashSet` под lock:
  состояние маленькое, а операции нечастые, зато инварианты проще.

### Файлы

- `Services/PlayerService.cs`

### Результат

Состояние игрока всегда читается целиком; обновление позиции не может
пересечься с сохранением в БД.


## 4. Клиент мог выдать себя за другого игрока

### Проблема

`MouseControllerHub.SendMousePosition(string userId, double x, double y)` и
`SendMouseClick(string userId,...)` передавали `userId` на сервер из браузера.
Клиент мог указать любой идентификатор, даже будучи авторизованным.

### Исправление

- Единственный источник идентификатора: `Context.User.Identity.Name`.
- Аргумент `userId` в старых сигнатурах оставлен только для совместимости со
  старым протоколом и игнорируется.
- Внутренние методы `SendMousePositionCoreAsync`/`SendMouseClickCoreAsync`
  берут имя из `Context.User`.
- Координаты проверяются на `double.IsFinite` и диапазон; при невалидных данных
  сообщение отбрасывается.
- `action` в `SendMouseClick` проверяется по белому списку
  (`mousedown`/`mouseup`).
- Добавлен серверный rate limit: не чаще 40 Гц на позицию и клик.
- `SendUserName` старого протокола оставлен безопасным no-op: сервер и так
  знает имя из cookie.

### Файлы

- `Hubs/MouseControllerHub.cs`

### Результат

Идентичность нельзя подделать аргументами SignalR. Проверено: после вызова
`SendMousePosition("SpoofedUser",...)` в БД появляется только реальный
пользователь, а не `SpoofedUser`.


## 5. Игроки и записи БД не удалялись при отключении

### Проблема

В исходном `MouseControllerHub` не было `OnDisconnectedAsync`. Игроки навсегда
оставались в `PlayerService`, а строки в БД `Players` не удалялись.

### Исправление

- В `PlayerService` добавлен учёт соединений:
  - `AddConnection(userId, connectionId)`: возвращает `true` для первого
    соединения пользователя;
  - `RemoveConnection(userId, connectionId)`: возвращает `true`, если закрыто
    последнее соединение.
- При подключении первого соединения игрок загружается из БД или создаётся
  заново.
- При отключении последнего соединения игрок удаляется из оперативного
  состояния и ставится в очередь удаления из БД.
- Несколько вкладок одного пользователя больше не конфликтуют: пока жива хотя
  бы одна вкладка, запись сохраняется.

### Файлы

- `Hubs/MouseControllerHub.cs`
- `Services/IPlayerService.cs`
- `Services/PlayerService.cs`

### Результат

- Нет «фантомных» игроков после закрытия браузера.
- Удаление из БД происходит только после последнего соединения.
- Один пользователь может иметь несколько вкладок.


## 6. Ошибки БД молча проглатывались

### Проблема

`PlayerRepositoryPostgress.PushDB` содержал:

```csharp
catch (Exception ex)
{
}
```

Из-за этого сбой БД не был виден ни в логах, ни вызывающему коду.

### Исправление

- `catch` удалён: репозиторий пробрасывает исключения наверх.
- `PlayerFlushService` централизованно логирует их и повторяет операцию.
- `SaveChangesAsync` и все запросы получают `CancellationToken`.
- `DeletePlayers` использует `ExecuteDeleteAsync` и батчи по 500 id, чтобы не
  упереться в лимит параметров SQL.
- Заглушка `catch` удалена, логирование добавлено в контроллере и background
  service.

### Файлы

- `Services/PlayerRepository.cs`
- `Services/PlayerFlushService.cs`

### Результат

Ошибки видны и диагностируемы, при этом приложение не падает и не теряет
изменения: операция повторяется.


## 7. Утечка scope и ошибки жизненного цикла фонового сервиса

### Проблема

`PlayerFlushService`:

- `var scope = _scope.CreateScope();` не освобождал scope → `DbContext`
  удерживался до сборки мусора;
- внутренний `while` был вложен во внешний без необходимости;
- исключение из `DeletePlayers` завершало сервис.

### Исправление

- `using IServiceScope scope = _scope.CreateScope();`: scope освобождается
  детерминированно.
- Один явный цикл с `Task.Delay` и `CancellationToken`.
- Ошибки перехватываются внутри итерации; сервис продолжает жить.
- Пустые списки игроков и удалений пропускаются без обращения к БД.

### Файлы

- `Services/PlayerFlushService.cs`

### Результат

Нет утечки `DbContext`, нет лишних запросов при пустом состоянии, сервис не
останавливается при ошибке.


## 8. Неверная конфигурация cookie-аутентификации

### Проблема

В `Program.cs` были указаны:

```csharp
options.LoginPath = "/Identity/Account/Login";
options.LogoutPath = "/Identity/Account/Logout";
options.AccessDeniedPath = "/Identity/Account/AccessDenied";
```

Но Razor Pages Identity не подключены через `MapRazorPages()`. Фактически
используется собственный `RegistrationController`. Редиректы `[Authorize]`
могли вести на несуществующие страницы.

### Исправление

- Пути перенастроены на реальные действия:
  - `/Registration/Login`
  - `/Registration/Logout`
  - `/Registration/Login` для `AccessDenied`.
- Явно добавлен `app.UseAuthentication()` перед `UseAuthorization()`.
- Добавлена защита от падения при проверке SecurityStamp, когда БД недоступна:
  middleware перед authentication ловит ошибки БД, удаляет недействительную
  cookie и перенаправляет на страницу входа с пояснением.

### Файлы

- `Program.cs`
- `Views/Registration/Login.cshtml`

### Результат

Редиректы ведут на существующие страницы. Просроченная cookie при недоступной
БД не даёт `500 Internal Server Error`, а приводит на форму входа с сообщением.


## 9. Слишком открытый CORS

### Проблема

Политика `AllowAll` разрешала любой origin, любой метод и любой заголовок.
Для приложения, работающего на том же origin, это лишняя поверхность атаки.

### Исправление

- `AllowAll` удалён.
- CORS включается только при наличии явного списка `Cors:AllowedOrigins` в
  конфигурации.
- Если список задан, используются конкретные origin-ы и `AllowCredentials()`
  для cookie-аутентификации.

### Файлы

- `Program.cs`

### Результат

По умолчанию cross-origin запросы запрещены; при необходимости интеграции
список можно включить в конфигурации.


## 10. Неинформативные ошибки БД на страницах входа/регистрации

### Проблема

При недоступном PostgreSQL `RegistrationController` выбрасывал исключение
Npgsql наружу, пользователь получал 500.

### Исправление

- Добавлен `ILogger<RegistrationController>`.
- `CreateAsync` и `PasswordSignInAsync` обёрнуты в `try/catch` для
  `DbException`, `DbUpdateException`, `TimeoutException`.
- Пользователю выводится сообщение: «Не удалось обратиться к базе данных…».
- Исправлено сообщение при неверном входе: теперь «Неверное имя или пароль»
  вместо «Неверный email или пароль» (вход выполняется по DisplayName).
- На странице входа показывается отдельный баннер при переходе с
  `?databaseUnavailable=1`.

### Файлы

- `Controllers/RegistrationController.cs`
- `Views/Registration/Login.cshtml`

### Результат

Проблемы инфраструктуры видны пользователю как понятное сообщение, а
разработчику в виде записи в логе.


## 11. EF-сущность `Player` и предупреждения nullable

### Проблема

- `Player` использовал конструктор с параметрами и не имел конструктора для
  EF Core;
- были неиспользуемые using-и;
- `LoginViewModel`, `RegisterViewModel` и `AuthUser` генерировали
  nullable-предупреждения.

### Исправление

- Добавлен приватный конструктор без параметров для EF Core.
- Добавлен метод `UpdatePosition`.
- Удалены неиспользуемые using-и.
- Строковые свойства view-моделей инициализируются `string.Empty`.
- Схема БД не менялась, миграции не требуются.

### Файлы

- `Models/Player.cs`
- `Models/LoginViewModel.cs`
- `Models/RegisterViewModel.cs`
- `Models/AuthUser.cs`

### Результат

Сборка проходит без предупреждений, модель корректно материализуется EF Core.


## 12. Некорректная HTML-разметка навигации

### Проблема

В `_Layout.cshtml` элементы `<li>` находились непосредственно внутри
`<div class="container-fluid">`, без `<ul>`. Кнопка мобильного меню ссылалась на
`.navbar-collapse`, которого не существовало.

### Исправление

- Добавлен корректный `<div class="collapse navbar-collapse" id="mainNav">`.
- Пункты меню обёрнуты в `<ul class="navbar-nav ms-auto">`.
- `data-bs-target` указывает на `#mainNav`.

### Файлы

- `Views/Shared/_Layout.cshtml`

### Результат

Валидная структура Bootstrap navbar и работающее мобильное меню.


## 13. Ошибка `28P01 password authentication failed`

Это не ошибка кода приложения, а несовпадение учётных данных PostgreSQL.
На порту `5432` в текущем окружении слушает Docker-контейнер `postgres`, у
которого пользователь `postgres` и пароль из user secrets не совпадают.

После внесённых исправлений приложение больше не останавливается из-за этой
ошибки, но вход/регистрация требуют корректной строки подключения.

Команды для проверки, какой сервер слушает порт:

```powershell
Get-NetTCPConnection -LocalPort 5432 -State Listen
docker ps
Get-Service postgresql*
```

Вариант с Docker-контейнером (пример с тестовыми данными):

```powershell
dotnet user-secrets set "ConnectionStrings:DefaultConnection" `
  "Host=127.0.0.1;Port=5432;Database=MvcUsersDb;Username=admin;Password=123456;Pooling=true;Timeout=60;CommandTimeout=60;"

docker exec postgres psql -U admin -d postgres -c "CREATE DATABASE \"MvcUsersDb\";"
dotnet ef database update
```

Вариант с локальной службой PostgreSQL:

```powershell
Start-Service postgresql-x64-18
dotnet user-secrets set "ConnectionStrings:DefaultConnection" `
  "Host=127.0.0.1;Port=5432;Database=MvcUsersDb;Username=postgres;Password=<password>;..."
dotnet ef database update
```

Если локальная служба и Docker одновременно используют `5432`, один из них
нужно остановить или перенастроить на другой порт. Пароль не следует хранить в
`appsettings.json` или коммитить.


## 14. Что осталось осознанно вне изменений

- Игровое состояние комнат хранится в памяти: перезапуск приложения обнуляет
  активные заезды. Для одного сервера и тестового проекта это приемлемо.
- Старый `Player` использует `int` координаты. Переход на `double` потребовал
  бы миграции БД; для новой игры координаты уже `double` и живут в `GameRoom`.
- В новом игровом хабе нет отдельного rate limiter, как в legacy-хабе. Ввод
  дешёвый, но при публичном развёртывании его стоит добавить.
- Автотесты добавлены в задании 2: 94 теста, покрытие 84,98% строк и 74,02%
  ветвей. Ручные проверки остаются для браузерного UI и реального PostgreSQL.
- Адреса запуска по-прежнему заданы в `Program.cs`. Их можно вынести в
  конфигурацию, если понадобятся другие порты.
