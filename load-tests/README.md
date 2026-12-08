# Нагрузочные тесты задания 5

Набор проверяет HTTP-профиль Rider Online через Locust и реальный обмен
SignalR через отдельный asyncio-пробник. Locust не исполняет JavaScript и не
держит WebSocket, поэтому два вида нагрузки разделены.

## Состав

| Файл | Назначение |
|---|---|
| `prepare_users.py` | Создаёт пул пользователей `load5_*` через страницу регистрации |
| `locustfile.py` | HTTP-профиль: вход, игровая страница, negotiate, статика |
| `signalr_probe.py` | Подключение к `/GameHub`, `JoinRoom`, `SendInput`, приём снимков |
| `analyze_load.py` | Сводка Locust и графики |
| `build_traceability.py` | Матрица трассируемости |
| `requirements.json` | Снимок требований для матрицы |
| `verification.json` | Снимок верификации для матрицы |

## Запуск

```powershell
python -m pip install -r load-tests/requirements.txt

python load-tests/prepare_users.py `
  --count 40 `
  --output "$env:TEMP/load5-users.json"

$env:LOAD_USERS_FILE = "$env:TEMP/load5-users.json"
$env:LOAD_BASE_URL = "https://127.0.0.1:7001"

python -m locust -f load-tests/locustfile.py `
  --headless -u 10 -r 2 -t 60s `
  --csv docs/testing-task-5/evidence/load/load-10u `
  --html docs/testing-task-5/evidence/load/load-10u.html `
  --only-summary --loglevel ERROR

python load-tests/signalr_probe.py `
  --users 10 --duration 30 `
  --users-file "$env:TEMP/load5-users.json" `
  --output docs/testing-task-5/evidence/load/signalr-10u.json

python load-tests/analyze_load.py
python load-tests/build_traceability.py
```

Приложение должно быть запущено на `https://127.0.0.1:7001`; сертификат
локальный самоподписанный, поэтому клиенты используют `verify=False`.
Пул пользователей и пароль являются тестовыми и не относятся к production.

## Ограничения

- Локальный loopback, один процесс Kestrel и PostgreSQL в Docker; результаты
  не являются паспортом production-мощности.
- HTTP-профиль не выполняет JavaScript и не рисует Canvas. Реальная игровая
  нагрузка измеряется `signalr_probe.py`.
- Windows timer resolution влияет на частоту снимков; отклонение 28-30 Гц
  учитывается в выводах.
- Для 200 HTTP-пользователей пул из 40 учётных записей переиспользуется;
  цель проверки: нагрузка, а не уникальность аккаунтов.
