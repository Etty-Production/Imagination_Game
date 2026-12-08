# Отчёт о покрытии тестами (задание 2)

**Дата:** 2026-11-30  
**Проект:** Rider Online (`Test_LR1`)  
**Инструмент:** Coverlet Collector 6.0.4 + `dotnet test`
(`XPlat Code Coverage`, Cobertura).

## Команда

```powershell
dotnet test Test_LR1.Tests/Test_LR1.Tests.csproj `
  --collect:"XPlat Code Coverage" `
  --settings coverlet.runsettings `
  --results-directory TestResults
```

Cobertura-файл создаётся в `TestResults/<guid>/coverage.cobertura.xml`.

## Итоговое покрытие

| Метрика | Покрыто | Всего | Процент |
|---|---:|---:|---:|
| Строки | 1166 | 1372 | **84,98%** |
| Ветви | 285 | 385 | **74,02%** |
| Тесты | 94 | 94 | **100% пройдено** |

Целевой порог **≥70%** достигнут по строкам и по ветвям.

## Что исключено из расчёта

В `coverlet.runsettings` исключены:

- `Test_LR1.Migrations.*`: миграции EF Core;
- `AspNetCoreGeneratedDocument.*`: сгенерированные Razor-представления;
- `**/Program.cs`: startup/configuration;
- `**/obj/**/*.cs`: `*.g.cs`, `*.generated.cs`, сгенерированный код;
- тестовая сборка (`IncludeTestAssembly = false`).

Бизнес-код игры, хубы, сервисы, контроллеры, модели, DTO и репозиторий остаются
в расчёте.

## Покрытие по ключевым файлам

| Файл | Строк покрыто | Всего строк | Покрытие |
|---|---:|---:|---:|
| `Game/World.cs` | 113 | 117 | 96,6% |
| `Game/GameRoom.cs` | 435 | 477 | 91,2% |
| `Game/GameService.cs` | 163 | 223 | 73,1% |
| `Game/Dtos.cs` | 51 | 51 | 100% |
| `Hubs/GameHub.cs` | 36 | 38 | 94,7% |
| `Hubs/MouseControllerHub.cs` | 67 | 98 | 68,4% |
| `Services/PlayerService.cs` | 94 | 106 | 88,7% |
| `Services/PlayerRepository.cs` | 62 | 62 | 100% |
| `Services/PlayerFlushService.cs` | 44 | 64 | 68,8% |
| `Controllers/RegistrationController.cs` | 52 | 80 | 65,0% |
| `Controllers/HomeController.cs` | 10 | 13 | 76,9% |
| `Models/Player.cs` | 20 | 24 | 83,3% |
| `Data/ApplicationDbContext.cs` | 7 | 7 | 100% |

Некоторые классы (прежде всего legacy `MouseControllerHub`, фоновый цикл
`PlayerFlushService` и ветки контроллера регистрации) покрыты не полностью, но
общий порог уверенно превышен.

## Как воспроизвести

```powershell
dotnet restore Test_LR1.slnx
dotnet build Test_LR1.slnx
dotnet test Test_LR1.Tests/Test_LR1.Tests.csproj `
  --collect:"XPlat Code Coverage" `
  --settings coverlet.runsettings `
  --results-directory TestResults
```

## Ограничения

- Coverlet считает только.NET-код; JavaScript Canvas (`game.js`) не входит в
  метрику, он проверялся сценариями в браузере.
- HTTP-интеграция использует in-process `WebApplicationFactory` и SQLite вместо
  PostgreSQL, поэтому проверяется EF Core/HTTP-пайплайн, но не поведение
  конкретной версии PostgreSQL.

