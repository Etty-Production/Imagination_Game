# Матрица трассируемости Rider Online

Матрица связывает 42 требования, 32 тест-кейса, 94 автотеста, UI/API-проверки задания 4 и нагрузочные работы задания 5.

Колонки: `TC`: тест-кейсы задания 3; `Автотесты`: `Test_LR1.Tests` задания 2; `Задание 4`: UI/API/security; `Задание 5`: нагрузка и линтер. Требования и верификация созданы в задании 1.

## Сводка

- Всего требований: **42** (BR 5, UR 8, FR 21, NFR 8).
- Прямое покрытие тест-кейсами: **22/42 (52.38%)**.
- Покрытие с учётом дочерних FR и других работ: **41/42 (97.62%)**.
- Тест-кейсы без требования: **0**.
- Требования без покрытия: **1** (NFR-06).

### Прямое покрытие по типам

| Тип | Всего | Покрыто TC | Доля |
|---|---:|---:|---:|
| BR | 5 | 0 | 0.0% |
| UR | 8 | 0 | 0.0% |
| FR | 21 | 21 | 100.0% |
| NFR | 8 | 1 | 12.5% |

FR покрыты тест-кейсами полностью: 21/21. NFR покрыты напрямую только на 1/8 (TC-30), остальные подтверждаются автотестами, нагрузочным стендом, статическим анализом или ручной проверкой.

## Матрица

| ID | Требование | TC | Автотесты | Задание 4 | Задание 5 | Верификация | Дефекты | Покрытие |
|---|---|---|---|---|---|---|---|---|
| BR-01 | Предоставить multiplayer-игру «гонка на выживание» на бесконечной трассе, в которую может… | - | GameServiceTests, GameRoomTests, UI GameData | - | - | PASS | - | Работы |
| BR-02 | Продемонстрировать клиент-серверную архитектуру с авторитетным сервером и real-time обмен… | - | WorldTests, GameRoomTests, SignalR probe T5 | - | - | PASS | - | TC через FR |
| BR-03 | Обеспечить безопасный доступ: игра доступна только аутентифицированным пользователям, дей… | - | AuthenticationHttpTests, MouseControllerHubTests, SecurityUiTests | SEC | - | PASS | - | TC через FR |
| BR-04 | Обеспечить устойчивость к недоступности БД и понятную диагностику ошибок. | - | PlayerFlushServiceTests, PlayerRepositoryTests, manual DB failure | - | - | PASS | - | TC через FR |
| BR-05 | Обеспечить сопровождаемость и учебную ценность проекта. | - | build, static analysis, requirements/verification | - | static analysis | PASS | - | Работы |
| UR-01 | Я могу зарегистрироваться и войти, чтобы играть под своим аккаунтом. | - | AuthenticationHttpTests, UI Login/Register | UI auth | - | PASS | - | TC через FR |
| UR-02 | Я могу автоматически попасть в свободную комнату, увидеть список комнат, выбрать или созд… | - | GameHubTests, GameServiceTests, UI rooms | UI rooms | - | PASS | - | TC через FR |
| UR-03 | Я могу управлять машиной клавиатурой, а сервер рассчитывает разгон, поворот, столкновения… | - | GameRoomTests, UI game | - | - | PASS | - | TC через FR |
| UR-04 | Во время заезда я вижу скорость, дистанцию, время, жизни, участников и лидеров. | - | UI GameData, HUD checks | UI HUD | - | PASS | - | TC через FR |
| UR-05 | При столкновении я теряю одну жизнь, останавливаюсь, а препятствие исчезает; при нуле жиз… | - | GameRoomTests, UI game | - | - | PASS | - | TC через FR |
| UR-06 | После выбывания я вижу плашку наблюдателя и камеру, следящую за лидирующим живым игроком. | - | manual TC-24, UI game | UI observer | - | PASS | - | TC через FR |
| UR-07 | Когда в комнате остаётся один живой участник, заезд автоматически завершается и начинаетс… | - | GameRoomTests, GameServiceTests | - | - | PASS | - | TC через FR |
| UR-08 | Если я выехал за край дороги, меня возвращает на ближайшую свободную полосу без потери жи… | - | GameRoomTests | - | - | PASS | - | TC через FR |
| FR-01 | Система регистрирует пользователя с уникальным отображаемым именем, email и паролем, пров… | TC-01, TC-02, TC-31 | AuthenticationHttpTests.Register_* | API registration | - | PASS | - | TC |
| FR-02 | Система выполняет вход по имени/паролю, сохраняет cookie-сессию и выполняет выход. | TC-03, TC-04 | AuthenticationHttpTests.Login_* | API login/logout | - | PASS | - | TC |
| FR-03 | Игровые SignalR-хабы доступны только аутентифицированным пользователям; идентификатор игр… | TC-05, TC-06 | MouseControllerHubTests, SecurityUiTests | SEC identity | - | PASS | - | TC |
| FR-04 | Клиент автоматически присоединяется к первой свободной комнате после подключения к `/Game… | TC-07 | GameHubTests.JoinRoom, GameServiceTests | - | - | PASS | - | TC |
| FR-05 | Клиент может запросить список комнат, войти в выбранную комнату или создать новую. | TC-08, TC-10 | GameHubTests.CreateRoom/GetRooms, UI rooms | UI rooms | - | PASS | - | TC |
| FR-06 | Комната вмещает не более 10 гонщиков; при попытке войти одиннадцатым сервер возвращает ош… | TC-09, TC-10 | GameRoomTests, GameServiceTests capacity | - | - | PASS | - | TC |
| FR-07 | Заезд проходит фазы `Countdown` (3 с), `Racing` и `RoundOver` (5 с). | TC-12 | GameRoomTests.Update_Countdown | - | - | PASS | - | TC |
| FR-08 | Заезд автоматически завершается, если живых нет или остался один живой при наличии более… | TC-13, TC-14 | GameRoomTests round-over | - | - | PASS | - | TC |
| FR-09 | Трасса бесконечна и генерируется детерминированно по seed-у; одна и та же полоса даёт оди… | TC-19, TC-20, TC-21 | WorldTests | - | - | PASS | - | TC |
| FR-10 | Сервер рассчитывает разгон, торможение, поворот и сглаживание ввода; клиент отправляет то… | TC-15, TC-22 | GameRoomTests.SetInput | - | - | PASS | - | TC |
| FR-11 | У гонщика три жизни. Столкновение уменьшает жизни на одну, обнуляет скорость и удаляет пр… | TC-16, TC-17, TC-20, TC-21 | GameRoomTests.Collision | - | - | PASS | - | TC |
| FR-12 | При потере последней жизни гонщик становится мёртвым и переходит в режим наблюдателя; нов… | TC-17 | GameRoomTests last-life | - | - | PASS | - | TC |
| FR-13 | Для мёртвого гонщика камера следует за лидирующим живым; при отсутствии живых, за последн… | TC-24 | manual spectator TC-24 | UI observer | - | PASS | - | TC |
| FR-14 | При выезде за границу дороги сервер выбирает ближайшую свободную полосу, выравнивает маши… | TC-18 | GameRoomTests.DriveOffRoad | - | - | PASS | - | TC |
| FR-15 | Сервер рассылает снимок комнаты с игроками, жизнями, лидером, таймером и уничтоженными пр… | TC-25 | GameServiceTests snapshot, UI negotiate, SignalR probe | API negotiate | SignalR probe | PASS | - | TC |
| FR-16 | HUD отображает скорость, дистанцию, время, жизни, список участников, лидера и состояние з… | TC-23 | UI GameData/Responsive | UI HUD | - | PASS | - | TC |
| FR-17 | При отключении игрока он удаляется из комнаты; пустая комната удаляется из менеджера комн… | TC-11 | GameServiceTests.Leave | - | - | PASS | - | TC |
| FR-18 | PostgreSQL хранит Identity-учётные записи и legacy-состояние таблицы `Players`; фоновый с… | TC-26 | PlayerRepositoryTests, PlayerFlushServiceTests | - | - | PASS | - | TC |
| FR-19 | Система сохраняет в PostgreSQL результаты завершённых заездов (победитель, дистанции, ста… | TC-28 | нет реализации, ISSUE-002 | - | - | FAIL | ISSUE-002 (Open); TC-28 FAIL | TC |
| FR-20 | При недоступной БД приложение не завершает работу; страница входа показывает понятное соо… | TC-27, TC-32 | AuthenticationHttpTests, manual database failure | - | - | PASS | - | TC |
| FR-21 | Legacy-хаб курсора остаётся совместимым со старым протоколом, игнорирует клиентский `user… | TC-06, TC-29 | MouseControllerHubTests | - | - | PASS | - | TC |
| NFR-01 | Производительность real-time | - | SignalR probe T5, GameServiceTests | - | load + SignalR probe | PASS | T5-001 (Resolved) | Работы |
| NFR-02 | Безопасность | - | SecurityUiTests, Postman security, MouseControllerHubTests | SEC | - | PASS | T4-003 (Resolved) | Работы |
| NFR-03 | Устойчивость к сбоям БД | - | PlayerFlushServiceTests, manual database failure | - | - | PASS | - | Работы |
| NFR-04 | Сопровождаемость | - | dotnet build, static analysis T5 | - | static analysis | PASS | - | Работы |
| NFR-05 | Автоматическая проверяемость | - | Test_LR1.Tests, 94 tests | - | - | PASS | ISSUE-001 (Resolved) | Работы |
| NFR-06 | Долговечность состояния | - | нет теста, ISSUE-002 | - | - | FAIL | ISSUE-002 (Open) | Нет |
| NFR-07 | Ограничение злоупотреблений | TC-30 | TC-30 FAIL, legacy rate-limit tests, ISSUE-003 | - | SignalR input load | FAIL | ISSUE-003 (Open); TC-30 FAIL | TC |
| NFR-08 | Совместимость и локализация | - | Playwright UI 15 tests, 4 browsers, mobile emulation | UI compatibility | - | PASS | T4-001 (Resolved); T4-002 (Resolved) | Работы |

## Требования без прямого тест-кейса

Прямых тест-кейсов нет у 20 требований: BR-01, BR-02, BR-03, BR-04, BR-05, UR-01, UR-02, UR-03, UR-04, UR-05, UR-06, UR-07, UR-08, NFR-01, NFR-02, NFR-03, NFR-04, NFR-05, NFR-06, NFR-08.

Из них 19 покрыты через дочерние FR, автотесты, UI/API-проверки или нагрузочный стенд. Единственное требование без тестовой проверки: **NFR-06**. Состояние комнат хранится в памяти и не переживает рестарт (ISSUE-002).

## Тесты без требования

Тест-кейсов без требования: **0**. Все 32 кейса имеют поле «Связанное требование».

В автотестах найден один сценарий вне SRS: `AuthenticationHttpTests.PrivacyPage_ReturnsContent`. Страница `/Home/Privacy` является шаблонной заглушкой и не описана в требованиях; тест можно считать избыточным или требующим отдельного требования.

## Зоны риска по дефектам

| Требование | Дефекты и падения | Статус | Риск |
|---|---|---|---|
| FR-19 | ISSUE-002, TC-28 FAIL | Open | Высокий: результаты заездов не сохраняются |
| NFR-06 | ISSUE-002 | Open | Высокий: состояние комнат теряется при рестарте |
| NFR-07 | ISSUE-003, TC-30 FAIL | Open | Средний: нет rate limit в GameHub |
| NFR-08 | T4-001, T4-002 | Resolved | Средний: мобильная вёрстка и консоль SignalR |
| NFR-02 | T4-003 | Resolved | Низкий: аудит аутентификации добавлен |
| NFR-01 | T5-001 | Resolved | Средний: частота снимков была 21,6 Гц |
| NFR-05 | ISSUE-001 | Resolved | Низкий: тесты добавлены в задании 2 |

Больше всего записей у FR-19, NFR-07 и NFR-08 (по 2). Открытые риски сосредоточены в FR-19/NFR-06 (долговечность) и NFR-07 (ограничение частоты).
