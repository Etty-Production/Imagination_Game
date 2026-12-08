# Статическая проверка кода

**Инструменты:** Roslyn analyzers через `dotnet format` 10.0.401,
`dotnet build -p:AnalysisMode=All`, `dotnet format whitespace`  
**Дата:** 2026-12-08

## 1. Исходная картина

`dotnet format analyzers --severity info` и `dotnet format whitespace
--verify-no-changes` выявили:

| Категория | Количество | Суть |
|---|---:|---|
| WHITESPACE | 4 | Лишние пробелы и отступы в контроллере, модели и представлении |
| CA1861 | 5 | Постоянные массивы в тестах вместо `static readonly` |
| xUnit2032 | 1 | `Assert.IsAssignableFrom` вместо точного `Assert.IsType` |
| SYSLIB1045 | 1 | Регулярное выражение без `GeneratedRegex` |
| CA1050 | 2 | ViewModel вне пространства имён |
| CA1822 | 1 | Метод `Kill` не использует состояние экземпляра |
| CA1873 | 9 | Потенциально дорогой аргумент логирования |
| ASP0027 | 1 | `public partial class Program` для `WebApplicationFactory` |

Итого: 24 замечания, из них 14 исправлено, 10 информационных оставлено
осознанно.

## 2. Что исправлено

- `LoginViewModel` и `RegisterViewModel` перенесены в `Test_LR1.Models`;
  `_ViewImports.cshtml` уже импортирует это пространство имён.
- `GameRoom.Kill` стал `static`, поскольку работает только с параметром.
- `AuthenticationHttpTests` использует `[GeneratedRegex]` для поиска
  antiforgery-токена; класс стал `partial`.
- В тестах массивы `["alice"]`, `["bob"]`, `["real-user"]` вынесены в
  `static readonly` поля.
- `Assert.IsAssignableFrom<Task>` заменён на
  `Assert.IsType<Task>(..., exactMatch: false)`.
- `dotnet format whitespace` исправил 4 нарушения форматирования.
- После правок `dotnet build` завершается с 0 ошибок и 0 предупреждений,
  `dotnet test` проходит 94 из 94 тестов.

## 3. Оставленные информационные замечания

### CA1873, 9 вхождений

Замечание указывает, что вычисление аргумента логирования может быть
избыточным при отключённом журнале. В проекте логируются простые значения:
имена пользователей, идентификаторы комнат и соединения. Затраты минимальны, а
переход на `LoggerMessage` увеличил бы объём кода. Замечание принято как
информационное; при росте нагрузки и включении verbose-логов стоит вернуться
к source-generated logging.

### ASP0027, 1 вхождение

`public partial class Program` нужен тестовому проекту для
`WebApplicationFactory<Program>`. Замечание оставлено осознанно:
удаление класса сломает `RiderWebApplicationFactory`.

## 4. Проверка

```powershell
dotnet format whitespace Test_LR1.slnx --verify-no-changes
dotnet format analyzers Test_LR1.slnx --verify-no-changes --severity info
dotnet build Test_LR1.slnx -p:AnalysisMode=All
dotnet test Test_LR1.slnx
```

Фактический результат:

- whitespace: 0 нарушений;
- analyzers: 10 info-замечаний (CA1873 ×9, ASP0027 ×1), 0 warning/error;
- build: 0 ошибок, 0 предупреждений;
- tests: 94 из 94 PASS.

Сырые выводы: `docs/testing-task-5/evidence/static-analysis-analyzers.txt` и
`static-analysis-whitespace.txt`.
