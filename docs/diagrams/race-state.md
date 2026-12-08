# Диаграмма состояний: заезд в комнате (GameRoom)

В качестве сущности с жизненным циклом выбран заезд в комнате. Его представляет
объект `GameRoom`, который управляет фазами отсчёта, гонки и подведения итогов,
а затем либо запускает новый заезд, либо удаляется вместе с пустой комнатой.

## Диаграмма

```mermaid
stateDiagram-v2
    [*] --> Countdown: комната создана, вошёл игрок

    state "Countdown — отсчёт 3 с" as Countdown
    state "Racing — гонка" as Racing
    state "RoundOver — итоги 5 с" as RoundOver
    state "Closed — комната удалена" as Closed

    Countdown --> Racing: таймер <= 0

    Racing --> RoundOver: нет живых или 1 живой при количестве участников больше одного
    Racing --> Racing: игрок теряет жизнь, но жив

    RoundOver --> Countdown: 5 с истекли; новый seed, жизни и позиции сброшены

    Countdown --> Closed: участников 0
    Racing --> Closed: участников 0
    RoundOver --> Closed: участников 0

    Closed --> [*]
```

## Таблица переходов

| Текущее состояние | Событие / условие | Следующее состояние | Действие |
|---|---|---|---|
| `[*]` | Создана комната, первый игрок добавлен | `Countdown` | `timer = 3 c`, игрок размещён на старте |
| `Countdown` | Новый игрок вошёл | `Countdown` | стартовая решётка пересчитана |
| `Countdown` | `timer <= 0` | `Racing` | `raceTime = 0`, обновлены места и лидер |
| `Racing` | Игрок столкнулся, `lives > 0` | `Racing` (без смены фазы) | `lives -= 1`, `speed = 0`, препятствие уничтожено |
| `Racing` | Игрок выехал за границу дороги | `Racing` (без смены фазы) | выбор ближайшей свободной полосы, выравнивание, `speed = 0`, жизнь сохраняется |
| `Racing` | Игрок потерял все жизни | `Racing` до проверки конца | игрок помечен `Alive = false` |
| `Racing` | `aliveCount == 0` **или** (`aliveCount == 1` и участников > 1) | `RoundOver` | `timer = 5 c`, определяется победитель |
| `RoundOver` | `timer <= 0` | `Countdown` | новый `WorldMap`, сброс жизней/позиций/ввода, `RoundNumber++` |
| `Countdown`, `Racing`, `RoundOver` | Все соединения закрыты, `racers.Count == 0` | `Closed` | `GameService` удаляет комнату из `_rooms` |
| `Closed` | - | `[*]` | комната больше не обновляется |

## Начальное и конечное состояния

- Начальное состояние: `Countdown`. Реальная комната создаётся только в момент
  первого входа игрока, поэтому отдельного публичного состояния «пустая
  комната» нет.
- Конечное состояние: `Closed`. `GameService` удаляет объект `GameRoom` из
  словаря комнат, и дальнейшие снимки для неё не формируются.

## Связь с кодом

- `Game/GameRoom.cs`: поля `_phase`, `_timer`, `_roundNumber`, методы
  `Update`, `CheckRoundEnd`, `BeginNextRound`.
- `Game/GameService.cs`: удаление пустой комнаты в `RemoveFromRoomInternal`.
- `Game/GameRoom.cs`: `RoundOverSeconds = 5`, `CountdownSeconds = 3`.

PlantUML-исходник: [race-state.puml](race-state.puml).
