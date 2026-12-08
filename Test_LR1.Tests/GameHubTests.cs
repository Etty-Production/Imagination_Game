using System.Security.Claims;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Test_LR1.Game;
using Test_LR1.Hubs;

namespace Test_LR1.Tests;

public sealed class GameHubTests
{
    private static GameService CreateGameService(out Mock<IClientProxy> allClients)
    {
        allClients = new Mock<IClientProxy>();
        allClients
            .Setup(proxy => proxy.SendCoreAsync(
                It.IsAny<string>(),
                It.IsAny<object?[]>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var hubClients = new Mock<IHubClients>();
        hubClients.SetupGet(clients => clients.All).Returns(allClients.Object);

        var hubContext = new Mock<IHubContext<GameHub>>();
        hubContext.SetupGet(context => context.Clients).Returns(hubClients.Object);

        return new GameService(hubContext.Object, NullLogger<GameService>.Instance);
    }

    private static GameHub CreateHub(
        GameService service,
        string connectionId,
        string userName,
        out Mock<IGroupManager> groups)
    {
        var caller = new Mock<ISingleClientProxy>();
        caller
            .Setup(proxy => proxy.SendCoreAsync(
                It.IsAny<string>(),
                It.IsAny<object?[]>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var clients = new Mock<IHubCallerClients>();
        clients.SetupGet(context => context.Caller).Returns(caller.Object);
        clients.SetupGet(context => context.All).Returns(caller.Object);

        groups = new Mock<IGroupManager>();
        groups
            .Setup(manager => manager.AddToGroupAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        groups
            .Setup(manager => manager.RemoveFromGroupAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var context = new Mock<HubCallerContext>();
        context.SetupGet(item => item.ConnectionId).Returns(connectionId);
        context.SetupGet(item => item.Items).Returns(new Dictionary<object, object?>());
        context.SetupGet(item => item.User).Returns(new ClaimsPrincipal(
            new ClaimsIdentity(
                [new Claim(ClaimTypes.Name, userName)],
                authenticationType: "Test")));

        var hub = new GameHub(service, NullLogger<GameHub>.Instance)
        {
            Context = context.Object,
            Clients = clients.Object,
            Groups = groups.Object
        };

        return hub;
    }

    [Fact]
    public async Task JoinRoom_AuthenticatedUser_JoinsGroupAndReturnsIdentity()
    {
        // Arrange
        GameService service = CreateGameService(out _);
        GameHub hub = CreateHub(service, "conn-1", "Alice", out Mock<IGroupManager> groups);

        // Act
        JoinResultDto result = await hub.JoinRoom(null);

        // Assert
        Assert.True(result.Success);
        Assert.Equal("conn-1", result.PlayerId);
        Assert.Equal("Alice", service.CreateSnapshot(result.RoomId!)!.Players[0].Name);
        groups.Verify(
            manager => manager.AddToGroupAsync(
                "conn-1",
                GameGroups.For(result.RoomId!),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task CreateRoom_CreatesSecondRoomForSameUser()
    {
        // Arrange
        GameService service = CreateGameService(out _);
        GameHub hub = CreateHub(service, "conn-1", "Alice", out _);
        JoinResultDto first = await hub.JoinRoom(null);

        // Act
        JoinResultDto second = await hub.CreateRoom();

        // Assert
        Assert.True(second.Success);
        Assert.NotEqual(first.RoomId, second.RoomId);
        Assert.Single(service.GetRooms());
    }

    [Fact]
    public async Task GetRooms_ReturnsSnapshotOfRooms()
    {
        // Arrange
        GameService service = CreateGameService(out _);
        GameHub hub = CreateHub(service, "conn-1", "Alice", out _);
        await hub.JoinRoom(null);

        // Act
        RoomInfoDto[] rooms = await hub.GetRooms();

        // Assert
        RoomInfoDto room = Assert.Single(rooms);
        Assert.Equal("countdown", room.Phase);
        Assert.Equal(1, room.Players);
    }

    [Fact]
    public async Task SendInput_WithoutJoin_DoesNotThrow()
    {
        // Arrange
        GameService service = CreateGameService(out _);
        GameHub hub = CreateHub(service, "conn-1", "Alice", out _);

        // Act
        Exception? exception = await Record.ExceptionAsync(() =>
            hub.SendInput(new InputDto { Throttle = true, Steer = 1 }));

        // Assert
        Assert.Null(exception);
    }

    [Fact]
    public async Task OnDisconnected_AfterJoining_RemovesPlayerAndRoom()
    {
        // Arrange
        GameService service = CreateGameService(out _);
        GameHub hub = CreateHub(service, "conn-1", "Alice", out _);
        await hub.JoinRoom(null);

        // Act
        await hub.OnDisconnectedAsync(null);

        // Assert
        Assert.Empty(service.GetRooms());
        Assert.Null(service.CreateSnapshot("room-1"));
    }
}
