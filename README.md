# Rider Online (Test_LR1)

Многопользовательская браузерная гонка на выживание на бесконечной
процедурной трассе. Игроки управляют машинами, теряют жизни при столкновениях,
наблюдают за лидером после выбывания и соревнуются в комнатах до 10 человек.
Игровую логику выполняет сервер: физику, столкновения, жизни, выбор лидера и
перезапуск заезда. Браузер отправляет управление и рисует полученное состояние
на Canvas.

Проект учебный и демонстрационный. Он показывает полный цикл: ASP.NET Core MVC +
Identity → SignalR → серверный игровой цикл → JavaScript Canvas-клиент →
EF Core/PostgreSQL.

## Содержание

- [Назначение и пользователи](#назначение-и-пользователи)
- [Технологический стек](#технологический-стек)
- [Архитектура](#архитектура)
- [Модули](#модули)
- [Точки интеграции](#точки-интеграции)
- [Сборка и запуск](#сборка-и-запуск)
- [Игровой процесс](#игровой-процесс)
- [Документация и ограничения](#документация-и-ограничения)

## Назначение и пользователи

Название проекта: Rider Online (solution `Test_LR1`).

Проект представляет многопользовательскую игру-выживание на бесконечной дороге.
Он также демонстрирует клиент-серверную архитектуру с авторитетным сервером,
обменом через SignalR и хранением учётных записей в PostgreSQL.

Исходная версия была демонстрацией положения курсора. Она не проверяла игровую
логику на сервере, не поддерживала комнаты и не показывала полноценный игровой
цикл. Текущая версия заменила курсор управляемой машиной и серверным заездом.

Игра рассчитана на зарегистрированных игроков и наблюдателей, а также на
преподавателей и разработчиков, которым нужно проверить архитектуру или
запустить проект.

| Пользователь | Потребность |
|---|---|
| Игрок (зарегистрированный) | Войти, выбрать/создать комнату, управлять машиной, видеть HUD и лидеров |
| Наблюдатель (выбывший игрок) | Смотреть заезд за лидирующим живым участником |
| Преподаватель / проверяющий | Оценить архитектуру, безопасность, качество реализации и документацию |
| Разработчик / сопровождающий | Понять модули, запустить проект, вносить изменения |

Административной панели и ролей в текущей версии нет.

## Технологический стек

| Слой | Технологии |
|---|---|
| Язык | C# / .NET 10 (`net10.0`) |
| Web | ASP.NET Core MVC, Razor Views |
| Real-time | ASP.NET Core SignalR, JavaScript-клиент SignalR |
| Аутентификация | ASP.NET Core Identity, cookie-аутентификация |
| Доступ к данным | Entity Framework Core 10, Npgsql |
| СУБД | PostgreSQL (в проверке использовался PostgreSQL 16) |
| Клиент | HTML5 Canvas, JavaScript (ES2020+), CSS |
| UI-библиотеки | Bootstrap, Bootstrap Icons (локальные файлы, без CDN) |
| Документация | Markdown, Mermaid, PlantUML-исходники диаграмм |

Внешних платных сервисов и API нет. Все статические библиотеки лежат в
`wwwroot`.

## Архитектура

```mermaid
flowchart LR
    subgraph Browser [Браузер]
        Page["Index.cshtml<br/>HUD и оверлеи"]
        GameJs["game.js<br/>Canvas, ввод, интерполяция"]
        SignalRJs["SignalR JS client"]
        Page --> GameJs --> SignalRJs
    end

    subgraph Server [ASP.NET Core 10]
        Mvc["MVC Controllers +<br/>Razor Views"]
        Identity["ASP.NET Core Identity<br/>+ cookie"]
        GameHub["GameHub<br/>/GameHub"]
        GameService["GameService<br/>комнаты + игровой цикл"]
        GameRoom["GameRoom<br/>физика, жизни, коллизии"]
        World["WorldMap / WorldGenerator<br/>бесконечная трасса"]
        LegacyHub["MouseControllerHub<br/>legacy, курсор"]
        PlayerService["PlayerService<br/>in-memory игроки"]
        Flush["PlayerFlushService<br/>фоновая запись"]
        Repo["PlayerRepository<br/>EF Core"]
        Db[("PostgreSQL<br/>MvcUsersDb")]
    end

    Mvc --> Identity
    Identity --> Db
    Page -.->|"HTTP GET /"| Mvc
    SignalRJs <-->|"WebSocket / SSE"| GameHub
    GameHub --> GameService
    GameService --> GameRoom
    GameRoom --> World
    LegacyHub --> PlayerService
    PlayerService --> Flush
    Flush --> Repo
    Repo --> Db
```

Основные потоки:

1. Браузер открывает `GET /` и получает Razor-страницу с Canvas и HUD.
2. Клиент подключается к `/GameHub` с cookie Identity.
3. Клиент вызывает `JoinRoom` и попадает в свободную комнату; другую комнату
   можно выбрать или создать в модальном окне.
4. Управление отправляется методом `SendInput`, обычно 10 раз в секунду.
5. Сервер обновляет физику в `GameService`/`GameRoom` (~60 Гц) и рассылает
   снимки состояния `Snapshot` (~30 Гц).
6. Клиент интерполирует позиции и рисует дорогу, препятствия, машины и HUD.
7. Выбывшие игроки остаются в комнате, а камера следует за лидером.
8. Фоновый `PlayerFlushService` сохраняет состояние legacy-игроков в `Players`
   и переживает недоступность БД с backoff-повторами.

### Поток снимка состояния

```mermaid
sequenceDiagram
    participant B as Browser
    participant H as GameHub
    participant S as GameService
    participant R as GameRoom

    B->>H: JoinRoom(roomId?)
    H->>S: Join(connectionId, user, room)
    S->>R: TryAddRacer(...)
    H-->>B: JoinResultDto
    loop Серверный тик ~60 Гц
        S->>R: Update(dt)
        R->>R: физика, жизни, коллизии, лимиты
    end
    loop Каждые ~33 мс
        S->>R: CreateSnapshot()
        S-->>B: Snapshot(players, lives, leader, destroyedObstacles)
    end
    B->>H: SendInput(steer, throttle, brake)
    H->>S: SetInput(connectionId, input)
    S->>R: SetInput(...)
```

### Комнаты и изоляция

- Комната представлена объектом `GameRoom` в памяти `GameService`; SignalR-группа
  имеет имя `game:{roomId}`.
- Максимум 10 участников на комнату.
- При создании комнаты или первом входе запускается отсчёт; отдельные комнаты
  существуют параллельно.
- В новой игре каждое SignalR-соединение является отдельным гонщиком; при его
  отключении участник удаляется из комнаты. Пустая комната удаляется.
- Legacy `PlayerService` удаляет запись игрока после закрытия его последнего
  соединения; это поведение не относится к новому `GameHub`.
- Для legacy-хаба курсора сохранена обратная совместимость и защита от
  подмены `userId`.

## Модули

| Модуль | Ответственность |
|---|---|
| `Program.cs` | Конфигурация DI, Identity, SignalR, БД, middleware, endpoints, фоновых сервисов |
| `Controllers/HomeController.cs` | Главная страница/ошибка |
| `Controllers/RegistrationController.cs` | Регистрация, вход, выход, обработка ошибок БД |
| `Hubs/GameHub.cs` | SignalR-транспорт игры, вход в комнаты, получение ввода, группы |
| `Hubs/MouseControllerHub.cs` | Legacy-хаб курсора: безопасная идентификация, rate limit |
| `Game/GameService.cs` | Менеджер комнат, игровой цикл, рассылка снимков и списка комнат |
| `Game/GameRoom.cs` | Физика машины, сглаживание ввода, жизни, столкновения, лидер, таймеры |
| `Game/World.cs` | Бесконечная дорога, детерминированные препятствия, кэш, разрушение |
| `Game/Dtos.cs` | DTO снимков, комнат, ввода и результата входа |
| `Game/GameGroups.cs` | Именование SignalR-групп комнат |
| `Services/PlayerService.cs` | In-memory состояние legacy-игроков и учёт соединений |
| `Services/PlayerFlushService.cs` | Фоновая запись/удаление игроков, backoff при ошибках БД |
| `Services/PlayerRepository.cs` | EF Core-репозиторий PostgreSQL, пакетные удаления |
| `Data/ApplicationDbContext.cs` | EF Core-контекст, `DbSet<Player>` и Identity-таблицы |
| `Models/*` | `Player`, view-модели входа/регистрации, `AuthUser`, `ErrorViewModel` |
| `Views/Home/Index.cshtml` | Экран игры, HUD, оверлеи, модальное окно комнат |
| `Views/Shared/_GameLayout.cshtml` | Полноэкранный layout игры |
| `Views/Registration/*` | Формы входа/регистрации |
| `wwwroot/js/game.js` | Canvas-рендерер, интерполяция, ввод, HUD, комнаты, эффекты |
| `wwwroot/css/game.css` | Оформление игрового интерфейса |
| `Migrations/*` | История схемы Identity и таблицы `Players` |
| `Test_LR1.Tests/*` | xUnit-тесты, SQLite-интеграция, HTTP-интеграция, покрытие |

Исходные документы: `GAME.md`, `ARCHITECTURE_FIXES.md`, `docs/requirements.md`,
`docs/verification.md`, `docs/diagrams/`.

## Точки интеграции

| Интеграция | Назначение | Где используется |
|---|---|---|
| PostgreSQL | Identity-учётки, таблица `Players`, история миграций | `ApplicationDbContext`, `PlayerRepository`, `RegistrationController` |
| SignalR `/GameHub` | real-time ввод и снимки состояния, группы комнат | `GameHub`, `GameService`, `game.js` |
| SignalR `/MouseControllerHub` | Legacy-демонстрация курсора | `MouseControllerHub` |
| Cookie Identity | аутентификация и авторизация SignalR-соединений | `Program.cs`, `[Authorize]` |
| Файловая система | Razor-представления, CSS/JS, `wwwroot`, миграции, user secrets | ASP.NET Core Static Files, dev-конфигурация |
| Браузер/HTTP(S) | доставка страницы и статики | `https://localhost:7001`, `http://localhost:7000` |

Внешних API, очередей, Redis и облачных storage в текущей версии нет.

## Сборка и запуск

### Требования

- .NET SDK 10.0;
- PostgreSQL 16+;
- браузер с поддержкой Canvas и WebSocket;
- `dotnet-ef`: если миграции применяются через CLI.

### 1. Настройка подключения

Строка подключения не хранится в репозитории. Она задаётся через user secrets:

```powershell
dotnet user-secrets set "ConnectionStrings:DefaultConnection" `
  "Host=127.0.0.1;Port=5432;Database=MvcUsersDb;Username=<user>;Password=<password>;Pooling=true;Timeout=60;CommandTimeout=60;" `
  --project Test_LR1
```

Альтернативно можно задать переменную окружения
`ConnectionStrings__DefaultConnection`.

### 2. Миграции

```powershell
dotnet tool install --global dotnet-ef   # если ещё не установлен
dotnet ef database update --project Test_LR1 --startup-project Test_LR1
```

### 3. Сборка и запуск

```powershell
dotnet restore Test_LR1.slnx
dotnet build Test_LR1.slnx
dotnet run --project Test_LR1/Test_LR1.csproj
```

Приложение слушает:

- `http://localhost:7000`
- `https://localhost:7001`

Если браузер не доверяет dev-сертификату:

```powershell
dotnet dev-certs https --trust
```

### 4. Первый сценарий

1. Открыть `https://localhost:7001`.
2. Зарегистрироваться или войти.
3. Игра подключит игрока к свободной трассе.
4. `W` или `↑` управляют газом, `S` или `↓` тормозом, `A` и `D` рулём.
5. Кнопка «Трассы» открывает список комнат, создание и переключение.
6. После выбывания камера следит за лидером, пока не закончится заезд.

## Игровой процесс

- У машины 3 жизни.
- Столкновение: −1 жизнь, скорость 0, препятствие исчезает для всех.
- При 0 жизней игрок становится наблюдателем.
- Выезд за дорогу: возврат на ближайшую свободную полосу без потери жизни.
- Заезд: отсчёт 3 секунды → гонка → 5 секунд итогов → новый заезд.
- Победа/перезапуск: когда в комнате с несколькими участниками остаётся один
  живой игрок.
- Спидометр показывает скорость в масштабе `0.12` от серверной скорости.

Подробнее: [GAME.md](GAME.md).

## Тестирование

В репозитории есть отдельный xUnit-проект `Test_LR1.Tests`:

```powershell
dotnet test Test_LR1.slnx
```

Он содержит модульные тесты (xUnit + Moq), SQLite-интеграцию репозитория и
HTTP-интеграцию ASP.NET Core через `WebApplicationFactory` с подменой
PostgreSQL на SQLite. Всего 94 теста.

Замер покрытия:

```powershell
dotnet test Test_LR1.Tests/Test_LR1.Tests.csproj `
  --collect:"XPlat Code Coverage" `
  --settings coverlet.runsettings `
  --results-directory TestResults
```

Фактическое покрытие после исключения миграций, `Program.cs` и
сгенерированных Razor-представлений:

- строки: 84,98% (1166 из 1372);
- ветви: 74,02% (285 из 385).

Подробнее: [docs/testing/coverage-report.md](docs/testing/coverage-report.md) и
[docs/task-report-2/REPORT.md](docs/task-report-2/REPORT.md).

План тестирования и результаты задания 3:

- [docs/testing/test-plan.md](docs/testing/test-plan.md);
- [docs/testing/checklist.md](docs/testing/checklist.md);
- [docs/testing/test-cases.md](docs/testing/test-cases.md);
- [docs/testing/defects.md](docs/testing/defects.md);
- [docs/task-report-3/REPORT.md](docs/task-report-3/REPORT.md).

Результаты задания 4:

- [docs/task-report-4/REPORT.md](docs/task-report-4/REPORT.md);
- [docs/testing-task-4/ui-compatibility.md](docs/testing-task-4/ui-compatibility.md);
- [docs/testing-task-4/api-testing.md](docs/testing-task-4/api-testing.md);
- [docs/testing-task-4/security-testing.md](docs/testing-task-4/security-testing.md);
- [docs/testing-task-4/defects.md](docs/testing-task-4/defects.md);
- [Test_LR1.UITests/README.md](Test_LR1.UITests/README.md);
- [tests/postman/README.md](tests/postman/README.md).

Результаты задания 5:

- [docs/task-report-5/REPORT.md](docs/task-report-5/REPORT.md);
- [docs/testing-task-5/test-plan.md](docs/testing-task-5/test-plan.md);
- [docs/testing-task-5/results.md](docs/testing-task-5/results.md);
- [docs/testing-task-5/static-analysis.md](docs/testing-task-5/static-analysis.md);
- [docs/testing-task-5/defects.md](docs/testing-task-5/defects.md);
- [docs/testing-task-5/traceability-matrix.md](docs/testing-task-5/traceability-matrix.md);
- [load-tests/README.md](load-tests/README.md).

## Документация и ограничения

- [GAME.md](GAME.md): игровые правила и архитектура игры.
- [ARCHITECTURE_FIXES.md](ARCHITECTURE_FIXES.md): журнал исправлений исходной
  архитектуры.
- [docs/requirements.md](docs/requirements.md): бизнес-, пользовательские,
  функциональные и нефункциональные требования.
- [docs/verification.md](docs/verification.md): матрица верификации требований.
- [docs/diagrams/](docs/diagrams/): use case и state-диаграммы.
- [docs/diagrams/use-cases.md](docs/diagrams/use-cases.md): use case диаграммы.
- [docs/diagrams/race-state.md](docs/diagrams/race-state.md): состояния заезда.
- [ISSUES.md](ISSUES.md): зарегистрированные расхождения и ограничения.
- [docs/task-report/REPORT.md](docs/task-report/REPORT.md): отчёт по заданию 1.
- [docs/task-report-2/REPORT.md](docs/task-report-2/REPORT.md): отчёт по
  тестированию (задание 2).
- [docs/task-report-3/REPORT.md](docs/task-report-3/REPORT.md): отчёт по
  тест-плану, чек-листу и тест-кейсам (задание 3).
- [docs/task-report-4/REPORT.md](docs/task-report-4/REPORT.md): отчёт по UI,
  API, безопасности и автоматизации (задание 4).
- [docs/task-report-5/REPORT.md](docs/task-report-5/REPORT.md): отчёт по
  нагрузке, линтеру и трассируемости (задание 5).

Текущий статус верификации: 39 из 42 требований PASS, 3 расхождения
зарегистрированы в `ISSUES.md` (2 открыты, 1 закрыт). `dotnet build` завершается
с 0 ошибок и 0 предупреждений.

### Известные ограничения

- Состояние комнат и заездов хранится в памяти процесса и не переживает
  перезапуск сервера.
- Результаты заездов не сохраняются в PostgreSQL; в БД хранятся Identity-учётки
  и legacy-состояние `Players`.
- В новом `GameHub` нет отдельного rate limiter для `SendInput` и создания
  комнат.
- Тестовый HTTP-хост использует SQLite вместо PostgreSQL, поэтому проверяется
  логика EF Core и HTTP-пайплайна, но не поведение конкретной версии PostgreSQL.
- Проект рассчитан на один серверный процесс; горизонтальное масштабирование
  с общим состоянием не настроено.
- Legacy-хаб `/MouseControllerHub` оставлен для обратной совместимости и не
  используется новым игровым экраном.

