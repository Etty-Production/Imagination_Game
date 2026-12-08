using System.Security.Claims;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Test_LR1.Hubs;
using Test_LR1.Models;
using Test_LR1.Services;

namespace Test_LR1.Tests;

public sealed class MouseControllerHubTests
{
    private static readonly string[] RealUserId = ["real-user"];

    private static MouseControllerHub CreateHub(
        PlayerService playerService,
        out List<(string Method, object?[] Args)> messages)
    {
        var sent = new List<(string Method, object?[] Args)>();
        messages = sent;

        var all = new Mock<ISingleClientProxy>();
        all
            .Setup(proxy => proxy.SendCoreAsync(
                It.IsAny<string>(),
                It.IsAny<object?[]>(),
                It.IsAny<CancellationToken>()))
            .Callback<string, object?[], CancellationToken>((method, args, _) =>
                sent.Add((method, args)))
            .Returns(Task.CompletedTask);

        var clients = new Mock<IHubCallerClients>();
        clients.SetupGet(context => context.All).Returns(all.Object);
        clients.SetupGet(context => context.Caller).Returns(all.Object);

        var context = new Mock<HubCallerContext>();
        context.SetupGet(item => item.ConnectionId).Returns("conn-1");
        context.SetupGet(item => item.Items).Returns(new Dictionary<object, object?>());
        context.SetupGet(item => item.User).Returns(new ClaimsPrincipal(
            new ClaimsIdentity(
                [new Claim(ClaimTypes.Name, "real-user")],
                authenticationType: "Test")));

        return new MouseControllerHub(
            playerService,
            Mock.Of<IServiceScopeFactory>(),
            NullLogger<MouseControllerHub>.Instance)
        {
            Context = context.Object,
            Clients = clients.Object
        };
    }

    [Fact]
    public async Task SendMousePosition_UsesAuthenticatedUserAndPersistsCoordinates()
    {
        // Arrange
        PlayerService players = new();
        players.AddPlayer(new Player("real-user", 100));
        MouseControllerHub hub = CreateHub(players, out List<(string Method, object?[] Args)> messages);

        // Act
        await hub.SendMousePosition("spoofed-user", 12.5, 34.5);

        // Assert
        Player player = Assert.IsType<Player>(players.GetPlayer("real-user"));
        Assert.Equal(12, player.Location_X);
        Assert.Equal(34, player.Location_Y);

        var message = Assert.Single(messages);
        Assert.Equal("ReceiveMousePosition", message.Method);
        Assert.Equal("real-user", message.Args[0]);
        Assert.Equal(12.5, message.Args[1]);
    }

    [Theory]
    [InlineData(double.NaN, 10)]
    [InlineData(10, double.PositiveInfinity)]
    [InlineData(1_000_000, 10)]
    public async Task SendMousePosition_InvalidCoordinates_DoesNotBroadcastOrPersist(double x, double y)
    {
        // Arrange
        PlayerService players = new();
        players.AddPlayer(new Player("real-user", 100));
        MouseControllerHub hub = CreateHub(players, out List<(string Method, object?[] Args)> messages);

        // Act
        await hub.SendMousePosition("spoofed-user", x, y);

        // Assert
        Player player = Assert.IsType<Player>(players.GetPlayer("real-user"));
        Assert.Equal(0, player.Location_X);
        Assert.Equal(0, player.Location_Y);
        Assert.Empty(messages);
    }

    [Fact]
    public async Task SendMousePosition_SecondCallWithinRateLimit_IsIgnored()
    {
        // Arrange
        PlayerService players = new();
        players.AddPlayer(new Player("real-user", 100));
        MouseControllerHub hub = CreateHub(players, out List<(string Method, object?[] Args)> messages);

        // Act
        await hub.SendMousePosition("any", 1, 1);
        await hub.SendMousePosition("any", 9, 9);

        // Assert
        Assert.Single(messages);
        Player player = Assert.IsType<Player>(players.GetPlayer("real-user"));
        Assert.Equal(1, player.Location_X);
        Assert.Equal(1, player.Location_Y);
    }

    [Theory]
    [InlineData("mousedown", true)]
    [InlineData("mouseup", true)]
    [InlineData("click", false)]
    [InlineData("", false)]
    public async Task SendMouseClick_ValidatesActionWhitelist(string action, bool shouldBroadcast)
    {
        // Arrange
        PlayerService players = new();
        MouseControllerHub hub = CreateHub(players, out List<(string Method, object?[] Args)> messages);

        // Act
        await hub.SendMouseClick("spoofed-user", action, 5, 6);

        // Assert
        if (shouldBroadcast)
        {
            var message = Assert.Single(messages);
            Assert.Equal("ReceiveMouseClick", message.Method);
            Assert.Equal("real-user", message.Args[0]);
            Assert.Equal(action, message.Args[1]);
        }
        else
        {
            Assert.Empty(messages);
        }
    }

    [Fact]
    public async Task OnDisconnected_LastSession_RemovesPlayerAndQueuesDatabaseDelete()
    {
        // Arrange
        PlayerService players = new();
        players.AddPlayer(new Player("real-user", 100));
        players.AddConnection("real-user", "conn-1");
        MouseControllerHub hub = CreateHub(players, out _);

        // Act
        await hub.OnDisconnectedAsync(null);

        // Assert
        Assert.Null(players.GetPlayer("real-user"));
        Assert.Equal(RealUserId, players.GetPlayersToDelete());
    }

    [Fact]
    public async Task SendUserName_IsSafeNoOp()
    {
        // Arrange
        PlayerService players = new();
        MouseControllerHub hub = CreateHub(players, out List<(string Method, object?[] Args)> messages);

        // Act
        await hub.SendUserName("spoofed-user");

        // Assert
        Assert.Empty(messages);
        Assert.Empty(players.GetAllPlayers());
    }
}
