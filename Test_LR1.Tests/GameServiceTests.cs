using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Test_LR1.Game;
using Test_LR1.Hubs;

namespace Test_LR1.Tests;

public sealed class GameServiceTests
{
    private static GameService CreateService(out Mock<IClientProxy> allClients)
    {
        allClients = new Mock<IClientProxy>();
        allClients
            .Setup(client => client.SendCoreAsync(
                It.IsAny<string>(),
                It.IsAny<object?[]>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var hubClients = new Mock<IHubClients>();
        hubClients.SetupGet(clients => clients.All).Returns(allClients.Object);

        var hub = new Mock<IHubContext<GameHub>>();
        hub.SetupGet(context => context.Clients).Returns(hubClients.Object);

        return new GameService(hub.Object, NullLogger<GameService>.Instance);
    }

    private static JoinResultDto Join(GameService service, string connectionId, string name, string? roomId = null)
        => service.Join(connectionId, name, roomId, createNewRoom: false);

    [Fact]
    public void Join_FirstPlayer_CreatesRoomAndReturnsIdentity()
    {
        // Arrange
        GameService service = CreateService(out _);

        // Act
        JoinResultDto result = Join(service, "conn-1", "Alice");
        RoomInfoDto[] rooms = service.GetRooms();

        // Assert
        Assert.True(result.Success);
        Assert.Equal("conn-1", result.PlayerId);
        Assert.NotNull(result.RoomId);
        RoomInfoDto room = Assert.Single(rooms);
        Assert.Equal(1, room.Players);
        Assert.Equal("countdown", room.Phase);
    }

    [Fact]
    public void Join_TwoPlayersInSameRoom_ReportsPlayerCount()
    {
        // Arrange
        GameService service = CreateService(out _);
        Join(service, "conn-1", "Alice");

        // Act
        JoinResultDto result = Join(service, "conn-2", "Bob");
        RoomInfoDto[] rooms = service.GetRooms();

        // Assert
        Assert.True(result.Success);
        RoomInfoDto room = Assert.Single(rooms);
        Assert.Equal(2, room.Players);
        Assert.Equal(2, service.CreateSnapshot(result.RoomId!)!.Players.Length);
    }

    [Fact]
    public void Join_EleventhPlayerInExplicitRoom_ReturnsCapacityError()
    {
        // Arrange
        GameService service = CreateService(out _);
        JoinResultDto first = Join(service, "conn-0", "Player 0");
        for (int index = 1; index < 10; index++)
        {
            Join(service, $"conn-{index}", $"Player {index}", first.RoomId);
        }

        // Act
        JoinResultDto result = Join(service, "conn-11", "Player 11", first.RoomId);
        RoomInfoDto[] rooms = service.GetRooms();

        // Assert
        Assert.False(result.Success);
        Assert.Contains("10", result.Error);
        Assert.Single(rooms);
        Assert.Equal(10, rooms[0].Players);
    }

    [Fact]
    public void Join_AutoWhenCurrentRoomIsFull_CreatesAnotherRoom()
    {
        // Arrange
        GameService service = CreateService(out _);
        JoinResultDto first = Join(service, "conn-0", "Player 0");
        for (int index = 1; index < 10; index++)
        {
            Join(service, $"conn-{index}", $"Player {index}", first.RoomId);
        }

        // Act
        JoinResultDto result = Join(service, "conn-11", "Player 11");
        RoomInfoDto[] rooms = service.GetRooms();

        // Assert
        Assert.True(result.Success);
        Assert.NotEqual(first.RoomId, result.RoomId);
        Assert.Equal(2, rooms.Length);
    }

    [Fact]
    public void CreateNewRoom_WhenPlayerAlreadyInRoom_MovesPlayerAndRemovesOldRoom()
    {
        // Arrange
        GameService service = CreateService(out _);
        JoinResultDto first = service.Join("conn-1", "Alice", null, createNewRoom: false);

        // Act
        JoinResultDto second = service.Join("conn-1", "Alice", null, createNewRoom: true);
        RoomInfoDto[] rooms = service.GetRooms();

        // Assert
        Assert.True(second.Success);
        Assert.NotEqual(first.RoomId, second.RoomId);
        RoomInfoDto room = Assert.Single(rooms);
        Assert.Equal(second.RoomId, room.Id);
        Assert.Equal(1, room.Players);
    }

    [Fact]
    public void Leave_LastPlayer_RemovesEmptyRoom()
    {
        // Arrange
        GameService service = CreateService(out _);
        JoinResultDto joined = Join(service, "conn-1", "Alice");

        // Act
        string? roomId = service.Leave("conn-1");
        RoomInfoDto[] rooms = service.GetRooms();

        // Assert
        Assert.Equal(joined.RoomId, roomId);
        Assert.Empty(rooms);
    }

    [Fact]
    public void Leave_UnknownConnection_ReturnsNull()
    {
        // Arrange
        GameService service = CreateService(out _);

        // Act
        string? roomId = service.Leave("unknown");

        // Assert
        Assert.Null(roomId);
    }

    [Fact]
    public void CreateSnapshot_UnknownRoom_ReturnsNull()
    {
        // Arrange
        GameService service = CreateService(out _);

        // Act
        GameSnapshotDto? snapshot = service.CreateSnapshot("missing");

        // Assert
        Assert.Null(snapshot);
    }

    [Fact]
    public void SetInput_UnknownConnection_DoesNotThrow()
    {
        // Arrange
        GameService service = CreateService(out _);

        // Act & Assert
        Exception? exception = Record.Exception(() =>
            service.SetInput("unknown", new InputDto { Throttle = true, Steer = 1 }));

        Assert.Null(exception);
    }

    [Fact]
    public async Task BroadcastRoomListAsync_SendsCurrentRoomsToAllClients()
    {
        // Arrange
        GameService service = CreateService(out Mock<IClientProxy> allClients);
        Join(service, "conn-1", "Alice");

        // Act
        await service.BroadcastRoomListAsync();

        // Assert
        allClients.Verify(
            client => client.SendCoreAsync(
                "RoomList",
                It.Is<object?[]>(args => args.Length == 1 && args[0] is RoomInfoDto[]),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }
}
