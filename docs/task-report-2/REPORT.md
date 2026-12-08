# Отчёт по заданию 2: тестирование Rider Online

**Дата:** 2026-11-30  
**Проект:** `Test_LR1` / Rider Online  
**Цель:** добавить модульные, интеграционные и сценарные тесты, проверить
переходы состояний и измерить покрытие (не ниже 70%).

## 1. Что сделано

Создан отдельный проект **`Test_LR1.Tests`** на xUnit.

Использованные инструменты и подходы:

- xUnit 2.9.3;
- Moq: моки зависимостей в unit-тестах;
- Microsoft.EntityFrameworkCore.Sqlite: интеграция с реляционной БД;
- Microsoft.AspNetCore.Mvc.Testing / `WebApplicationFactory<Program>`:
  HTTP-интеграция in-process;
- Coverlet Collector: измерение покрытия;
- `coverlet.runsettings`: исключение миграций, startup-конфигурации и
  сгенерированного Razor-кода.

`Program.cs` сделан `public partial class Program` только для доступа
`WebApplicationFactory`; поведение приложения не изменилось. В `GameRoom`
добавлен необязательный параметр `WorldConfig` для детерминированных сценариев;
production-конструктор без параметра работает как раньше через случайный seed.

## 2. Структура тестов

| Файл | Тип | Что проверяет |
|---|---|---|
| `WorldTests.cs` | Unit | Детерминизм полос, ожидаемые координаты, проходимость, границы дороги, уничтожение препятствий |
| `PlayerServiceTests.cs` | Unit | Добавление/клонирование, сессии, очередь удаления, acknowledgement, потоки, негативные входы |
| `GameRoomTests.cs` | Unit + scenario | Countdown → Racing → RoundOver → Countdown, жизни, столкновения, удаление препятствия, возврат на дорогу, capacity, NaN-ввод |
| `GameServiceTests.cs` | Unit | Комнаты, автоподбор, capacity, переключение/удаление комнат, snapshot, `RoomList` |
| `GameHubTests.cs` | Unit | Join/Create/GetRooms/SendInput/Disconnect через моки SignalR |
| `MouseControllerHubTests.cs` | Unit | Игнорирование клиентского `userId`, валидация координат, whitelist действий, rate limit, удаление при disconnect |
| `PlayerFlushServiceTests.cs` | Unit | Push/Delete, acknowledgement очереди, отсутствие вызовов при пустом состоянии; моки репозитория и scope |
| `PlayerRepositoryTests.cs` | Integration (SQLite) | Вставка, обновление, удаление, `GetFromDB`, cancellation |
| `AuthenticationHttpTests.cs` | Integration (HTTP) | GET-страницы, antiforgery, регистрация, вход, неверный пароль, валидация |

`RiderWebApplicationFactory.cs` заменяет PostgreSQL на изолированную SQLite
in-memory БД и поднимает реальный HTTP-пайплайн ASP.NET Core.

## 3. Соблюдение требований к тестам

| Требование | Как выполнено |
|---|---|
| Arrange, Act, Assert | Все ключевые тесты разделены на комментарии `// Arrange`, `// Act`, `// Assert` |
| Понятные названия | Имена в формате `Метод_Условие_ОжидаемыйРезультат` |
| Параметризованные тесты | `[Theory]` + `[InlineData]` в мире, PlayerService, MouseControllerHub, репозитории, countdown |
| Негативные тесты | NaN/бесконечные координаты, невалидный email, неверный пароль, неизвестные id, пустые коллекции, 11-й игрок, неверное действие |
| Независимость | Каждый тест создаёт своё состояние; SQLite-БД отдельная на тест; HTTP-пользователи уникальны по GUID |
| Моки в unit-тестах | Moq для `IHubContext`, `IClientProxy`, `IGroupManager`, `IPlayerRepository`, `IServiceScopeFactory` |
| Заглушки HTTP/внешних сервисов | Внешних HTTP-сервисов в проекте нет; HTTP-интеграция использует in-process `WebApplicationFactory`/TestServer, а внешняя СУБД заменена SQLite-заглушкой |

## 4. Сценарные тесты переходов состояний

Сценарий `Collision_WhenLastLifeIsLost_EntersRoundOverAndResetsNextRound`
проходит цепочку:

1. комната создаётся в `Countdown`;
2. после 3 секунд переходит в `Racing`;
3. игрок едет в препятствия и теряет 3 жизни;
4. `Racing` → `RoundOver` при одном живом из двух;
5. после 5 секунд начинается `Countdown` нового заезда;
6. проверяются сброс жизней, новый `RoundNumber`, очистка уничтоженных
   препятствий;
7. после нового отсчёта снова начинается `Racing`.

Это соответствует state-диаграмме из задания 1:
`docs/diagrams/race-state.md`.

## 5. Результаты

```powershell
dotnet build Test_LR1.slnx
dotnet test Test_LR1.Tests/Test_LR1.Tests.csproj
```

- **94 теста**, все проходят.
- **84,98% строк** (1166/1372).
- **74,02% ветвей** (285/385).
- Порог 70% выполнен.
- `dotnet build`: 0 ошибок, 0 предупреждений.

Подробная матрица: [../testing/coverage-report.md](../testing/coverage-report.md).

## 6. Как запускать

```powershell
# Обычный прогон
dotnet test Test_LR1.slnx

# Покрытие
dotnet test Test_LR1.Tests/Test_LR1.Tests.csproj `
  --collect:"XPlat Code Coverage" `
  --settings coverlet.runsettings `
  --results-directory TestResults
```

Результат Cobertura: `TestResults/<guid>/coverage.cobertura.xml`.

## 7. Влияние на документацию и дефекты

- **ISSUE-001** (отсутствие автотестов, NFR-05) закрыт: тесты добавлены,
  `NFR-05` переведён в PASS.
- Открытыми остаются:
  - **ISSUE-002**: нет сохранения состояния и результатов заездов;
  - **ISSUE-003**: нет rate limit в новом `GameHub`.
- Обновлены `README.md`, `docs/verification.md`, `ISSUES.md`,
  `docs/task-report/REPORT.md`.

## 8. Ограничения

- Покрытие считается только по C#; JavaScript Canvas-рендерер не входит в
  метрику Coverlet.
- SQLite является тестовой заглушкой СУБД. Поведение PostgreSQL, включая
  особенности провайдера и реальные миграции, здесь не проверяется.
- SignalR проверяется через unit-тесты хаба и сервиса, а не полноценным
  браузерным E2E-сокетом.
- Внешних HTTP-сервисов в приложении нет, поэтому HTTP-заглушка внешнего
  сервиса не создавалась; вместо неё используется in-process TestServer и
  подмена БД.

