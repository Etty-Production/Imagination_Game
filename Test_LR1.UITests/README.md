# Test_LR1.UITests

UI-тесты Rider Online на Playwright .NET. Проект не входит в `Test_LR1.slnx`,
поскольку для запуска нужны поднятое приложение и установленные браузеры
Playwright.

## Архитектура

- `Infrastructure/PlaywrightFixture.cs` запускает один браузер на прогон.
- `Infrastructure/UiTestBase.cs` создаёт изолированный контекст, собирает
  ошибки консоли и сети, делает скриншот при падении.
- `Pages/` содержит Page Object для лендинга, входа, регистрации и игры.
- `Tests/` содержит проверки вёрстки, адаптивности, данных, безопасности и
  мобильной эмуляции.

## Браузеры

```powershell
$env:PLAYWRIGHT_BROWSER = "chrome"    # установленный Google Chrome
$env:PLAYWRIGHT_BROWSER = "msedge"    # установленный Microsoft Edge
$env:PLAYWRIGHT_BROWSER = "firefox"
$env:PLAYWRIGHT_BROWSER = "webkit"    # движок Safari
$env:PLAYWRIGHT_BROWSER = "chromium"  # встроенный Chromium Playwright
```

WebKit на Windows является приближением Safari: нативный Safari в этой среде
недоступен.

## Запуск

Приложение должно слушать `http://127.0.0.1:7000`. Адрес меняется переменной
`RIDER_BASE_URL`.

```powershell
dotnet build Test_LR1.UITests/Test_LR1.UITests.csproj
$env:RIDER_BASE_URL = "http://127.0.0.1:7000"

foreach ($browser in "chrome", "msedge", "firefox", "webkit") {
  $env:PLAYWRIGHT_BROWSER = $browser
  dotnet test Test_LR1.UITests/Test_LR1.UITests.csproj --no-build
}
```

Первый запуск требует установки браузеров:

```powershell
powershell -ExecutionPolicy Bypass `
  -File Test_LR1.UITests/bin/Debug/net10.0/playwright.ps1 `
  install chromium firefox webkit
```

## Артефакты

Скриншоты и TRX-отчёты сохраняются в
`docs/testing-task-4/evidence/ui/<browser>/`. При падении теста дополнительно
создаются `failures/<test>-<timestamp>.png` и текстовый лог с URL, ошибками
консоли и неуспешными запросами.

## Тестовые данные

Каждый тест регистрирует собственного пользователя `qa4_<guid>`; данные не
переиспользуются между тестами. Ожидания явные: `WaitForSelectorAsync`,
`WaitForURLAsync`, `WaitForFunctionAsync`, без фиксированных пауз в шагах
сценария.
