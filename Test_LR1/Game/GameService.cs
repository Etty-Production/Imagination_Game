using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.AspNetCore.SignalR;
using Test_LR1.Hubs;

namespace Test_LR1.Game;

/// <summary>
/// Менеджер комнат и игровой цикл. Один экземпляр на приложение: комнаты
/// обновляются в фоне, а клиенты получают снимки состояния 30 раз в секунду.
/// </summary>
public sealed class GameService : BackgroundService
{
    private const double PhysicsTickMilliseconds = 16d;
    // 30 мс вместо 1/30 с: при 16-мс таймере снимок иначе уходит каждый
    // третий тик, и фактическая частота падает примерно до 21-22 Гц.
    private const double BroadcastIntervalSeconds = 0.03d;
    private const double MaxFrameSeconds = 0.1d;

    private readonly IHubContext<GameHub> _hub;
    private readonly ILogger<GameService> _logger;
    private readonly ConcurrentDictionary<string, GameRoom> _rooms = new();
    private readonly ConcurrentDictionary<string, string> _connections = new();
    private readonly object _roomsGate = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private int _roomSequence;

    public GameService(IHubContext<GameHub> hub, ILogger<GameService> logger)
    {
        _hub = hub;
        _logger = logger;
    }

    public RoomInfoDto[] GetRooms()
    {
        lock (_roomsGate)
        {
            return _rooms.Values
                .OrderBy(r => r.Sequence)
                .Select(r => new RoomInfoDto
                {
                    Id = r.Id,
                    Name = r.Name,
                    Players = r.Count,
                    Capacity = GameRoom.Capacity,
                    Phase = r.PhaseLabel,
                    Joinable = r.Count < GameRoom.Capacity
                })
                .ToArray();
        }
    }

    public JoinResultDto Join(string connectionId, string? userName, string? requestedRoomId, bool createNewRoom)
    {
        GameRoom target;
        string? previousRoomId = null;
        bool createdRoom = false;

        lock (_roomsGate)
        {
            _connections.TryGetValue(connectionId, out previousRoomId);

            if (!createNewRoom
                && !string.IsNullOrWhiteSpace(requestedRoomId)
                && string.Equals(previousRoomId, requestedRoomId, StringComparison.Ordinal)
                && _rooms.TryGetValue(requestedRoomId, out GameRoom? currentRoom)
                && currentRoom.HasRacer(connectionId))
            {
                return Success(currentRoom, connectionId, previousRoomId);
            }

            GameRoom? candidate;
            if (createNewRoom)
            {
                candidate = CreateRoomInternal();
                createdRoom = true;
            }
            else if (!string.IsNullOrWhiteSpace(requestedRoomId))
            {
                if (!_rooms.TryGetValue(requestedRoomId, out candidate))
                {
                    return Failure("Трасса не найдена.");
                }

                if (candidate.Count >= GameRoom.Capacity)
                {
                    return Failure("На трассе уже 10 гонщиков.");
                }
            }
            else
            {
                candidate = _rooms.Values
                    .OrderBy(r => r.Sequence)
                    .FirstOrDefault(r => r.Count < GameRoom.Capacity);

                if (candidate is null)
                {
                    candidate = CreateRoomInternal();
                    createdRoom = true;
                }
            }

            if (previousRoomId is not null && !string.Equals(previousRoomId, candidate.Id, StringComparison.Ordinal))
            {
                RemoveFromRoomInternal(previousRoomId, connectionId);
            }

            if (!candidate.TryAddRacer(connectionId, userName ?? "Гонщик", out _))
            {
                if (createdRoom)
                {
                    _rooms.TryRemove(candidate.Id, out _);
                }

                return Failure("Не удалось занять место на трассе.");
            }

            _connections[connectionId] = candidate.Id;
            target = candidate;
        }

        _logger.LogInformation(
            "Игрок {ConnectionId} вошёл в комнату {RoomId} ({Players}/{Capacity})",
            connectionId,
            target.Id,
            target.Count,
            GameRoom.Capacity);

        return new JoinResultDto
        {
            Success = true,
            RoomId = target.Id,
            RoomName = target.Name,
            PlayerId = connectionId,
            PreviousRoomId = previousRoomId,
            Capacity = GameRoom.Capacity
        };
    }

    public string? Leave(string connectionId)
    {
        string? roomId;

        lock (_roomsGate)
        {
            if (!_connections.TryRemove(connectionId, out roomId))
            {
                return null;
            }

            RemoveFromRoomInternal(roomId, connectionId);
        }

        _logger.LogInformation("Игрок {ConnectionId} покинул комнату {RoomId}", connectionId, roomId);
        return roomId;
    }

    public void SetInput(string connectionId, InputDto? input)
    {
        if (!_connections.TryGetValue(connectionId, out string? roomId))
        {
            return;
        }

        if (_rooms.TryGetValue(roomId, out GameRoom? room))
        {
            room.SetInput(connectionId, input);
        }
    }

    public GameSnapshotDto? CreateSnapshot(string roomId)
    {
        if (!_rooms.TryGetValue(roomId, out GameRoom? room))
        {
            return null;
        }

        return room.CreateSnapshot(_clock.Elapsed.TotalSeconds);
    }

    public async Task BroadcastRoomListAsync()
    {
        RoomInfoDto[] rooms = GetRooms();

        try
        {
            await _hub.Clients.All.SendAsync("RoomList", rooms);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Не удалось разослать список комнат");
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(PhysicsTickMilliseconds));
        double lastTick = _clock.Elapsed.TotalSeconds;
        double lastBroadcast = 0d;

        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                double now = _clock.Elapsed.TotalSeconds;
                double delta = now - lastTick;
                lastTick = now;

                if (delta > 0d)
                {
                    UpdateRooms(Math.Min(delta, MaxFrameSeconds));
                }

                if (now - lastBroadcast >= BroadcastIntervalSeconds)
                {
                    lastBroadcast = now;
                    await BroadcastSnapshotsAsync(now);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Штатная остановка приложения.
        }
    }

    private void UpdateRooms(double deltaSeconds)
    {
        foreach (GameRoom room in _rooms.Values)
        {
            try
            {
                room.Update(deltaSeconds);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Ошибка обновления комнаты {RoomId}", room.Id);
            }
        }
    }

    private async Task BroadcastSnapshotsAsync(double serverTime)
    {
        List<Task> sends = new(_rooms.Count);

        foreach (GameRoom room in _rooms.Values)
        {
            if (room.Count == 0)
            {
                continue;
            }

            GameSnapshotDto snapshot = room.CreateSnapshot(serverTime);
            sends.Add(SendSafeAsync(room.GroupName, snapshot));
        }

        if (sends.Count > 0)
        {
            await Task.WhenAll(sends);
        }
    }

    private async Task SendSafeAsync(string groupName, GameSnapshotDto snapshot)
    {
        try
        {
            await _hub.Clients.Group(groupName).SendAsync("Snapshot", snapshot);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Не удалось отправить снимок комнаты {RoomId}", snapshot.RoomId);
        }
    }

    private GameRoom CreateRoomInternal()
    {
        int sequence = ++_roomSequence;
        var room = new GameRoom($"room-{sequence}", $"Трасса {sequence}", sequence);
        _rooms[room.Id] = room;
        return room;
    }

    private void RemoveFromRoomInternal(string roomId, string connectionId)
    {
        if (!_rooms.TryGetValue(roomId, out GameRoom? room))
        {
            return;
        }

        room.TryRemoveRacer(connectionId);

        if (room.Count == 0)
        {
            _rooms.TryRemove(roomId, out _);
        }
    }

    private static JoinResultDto Success(GameRoom room, string connectionId, string? previousRoomId)
    {
        return new JoinResultDto
        {
            Success = true,
            RoomId = room.Id,
            RoomName = room.Name,
            PlayerId = connectionId,
            PreviousRoomId = previousRoomId,
            Capacity = GameRoom.Capacity
        };
    }

    private static JoinResultDto Failure(string error)
    {
        return new JoinResultDto
        {
            Success = false,
            Error = error
        };
    }
}
