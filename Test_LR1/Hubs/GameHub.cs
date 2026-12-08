using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Test_LR1.Game;

namespace Test_LR1.Hubs;

/// <summary>
/// Тонкий транспортный слой: идентификация игрока берётся из cookie-аутентификации,
/// а не из аргументов, присланных клиентом. Вся игровая логика находится в GameService.
/// </summary>
[Authorize]
public sealed class GameHub : Hub
{
    private readonly GameService _game;
    private readonly ILogger<GameHub> _logger;

    public GameHub(GameService game, ILogger<GameHub> logger)
    {
        _game = game;
        _logger = logger;
    }

    public Task<JoinResultDto> JoinRoom(string? roomId) => JoinInternalAsync(roomId, createNewRoom: false);

    public Task<JoinResultDto> CreateRoom() => JoinInternalAsync(null, createNewRoom: true);

    public Task<RoomInfoDto[]> GetRooms() => Task.FromResult(_game.GetRooms());

    public Task SendInput(InputDto input)
    {
        _game.SetInput(Context.ConnectionId, input);
        return Task.CompletedTask;
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        _game.Leave(Context.ConnectionId);
        await _game.BroadcastRoomListAsync();
        await base.OnDisconnectedAsync(exception);
    }

    private async Task<JoinResultDto> JoinInternalAsync(string? roomId, bool createNewRoom)
    {
        string name = Context.User?.Identity?.Name ?? "Гонщик";
        JoinResultDto result = _game.Join(Context.ConnectionId, name, roomId, createNewRoom);

        if (!result.Success || result.RoomId is null)
        {
            return result;
        }

        if (!string.IsNullOrEmpty(result.PreviousRoomId)
            && !string.Equals(result.PreviousRoomId, result.RoomId, StringComparison.Ordinal))
        {
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, GameGroups.For(result.PreviousRoomId));
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, GameGroups.For(result.RoomId));

        GameSnapshotDto? snapshot = _game.CreateSnapshot(result.RoomId);
        if (snapshot is not null)
        {
            await Clients.Caller.SendAsync("Snapshot", snapshot);
        }

        await _game.BroadcastRoomListAsync();
        _logger.LogInformation("Клиент {ConnectionId} подключён к SignalR-группе {RoomId}", Context.ConnectionId, result.RoomId);

        return result;
    }
}
