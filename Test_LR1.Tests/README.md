# Test_LR1.Tests

xUnit-проект для Rider Online.

## Быстрый запуск

```powershell
dotnet test Test_LR1.slnx
```

## Покрытие

```powershell
dotnet test Test_LR1.Tests/Test_LR1.Tests.csproj `
  --collect:"XPlat Code Coverage" `
  --settings coverlet.runsettings `
  --results-directory TestResults
```

Текущее покрытие: **84,98% строк**, **74,02% ветвей**.  
Подробности: [../docs/testing/coverage-report.md](../docs/testing/coverage-report.md).

## Категории тестов

- `WorldTests`: процедурная трасса и коллизии;
- `PlayerServiceTests`: in-memory состояние и очередь удалений;
- `GameRoomTests`: физика, жизни и переходы состояний;
- `GameServiceTests`: комнаты и снимки;
- `GameHubTests`: игровой SignalR-хаб;
- `MouseControllerHubTests`: legacy-хаб курсора;
- `PlayerFlushServiceTests`: фоновое сохранение;
- `PlayerRepositoryTests`: EF Core + SQLite;
- `AuthenticationHttpTests`: HTTP-пайплайн ASP.NET Core.

Интеграционные тесты используют изолированную SQLite in-memory БД и
`WebApplicationFactory`. Внешних HTTP-сервисов в проекте нет.

