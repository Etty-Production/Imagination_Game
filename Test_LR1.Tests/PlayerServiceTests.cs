using Test_LR1.Models;
using Test_LR1.Services;

namespace Test_LR1.Tests;

public sealed class PlayerServiceTests
{
    private static readonly string[] AliceId = ["alice"];
    private static readonly string[] BobId = ["bob"];

    [Fact]
    public void AddPlayer_ValidPlayer_AddsCloneOnlyOnce()
    {
        // Arrange
        PlayerService service = new();
        Player player = new("alice", 100) { Location_X = 10, Location_Y = 20 };

        // Act
        bool added = service.AddPlayer(player);
        bool addedAgain = service.AddPlayer(player);

        // Assert
        Assert.True(added);
        Assert.False(addedAgain);

        player.Location_X = 999;
        Player? stored = service.GetPlayer("alice");
        Assert.NotNull(stored);
        Assert.Equal(10, stored.Location_X);
        Assert.Equal(20, stored.Location_Y);
        Assert.NotSame(player, stored);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void AddPlayer_EmptyUserId_ReturnsFalse(string userId)
    {
        // Arrange
        PlayerService service = new();

        // Act
        bool added = service.AddPlayer(new Player(userId, 100));

        // Assert
        Assert.False(added);
        Assert.Empty(service.GetAllPlayers());
    }

    [Fact]
    public void AddConnection_FirstAndLastConnection_UsesPerUserSessionTracking()
    {
        // Arrange
        PlayerService service = new();

        // Act
        bool first = service.AddConnection("alice", "tab-1");
        bool second = service.AddConnection("alice", "tab-2");
        bool removedFirst = service.RemoveConnection("alice", "tab-1");
        bool removedLast = service.RemoveConnection("alice", "tab-2");

        // Assert
        Assert.True(first);
        Assert.False(second);
        Assert.False(removedFirst);
        Assert.True(removedLast);
    }

    [Fact]
    public void RemoveConnection_UnknownSession_ReturnsTrue()
    {
        // Arrange
        PlayerService service = new();

        // Act
        bool removed = service.RemoveConnection("unknown", "connection");

        // Assert
        Assert.True(removed);
    }

    [Fact]
    public void DeletePlayer_ExistingPlayer_QueuesIdAndRemovesPlayer()
    {
        // Arrange
        PlayerService service = new();
        service.AddPlayer(new Player("alice", 100));

        // Act
        bool deleted = service.DeletePlayer("alice");

        // Assert
        Assert.True(deleted);
        Assert.Null(service.GetPlayer("alice"));
        Assert.Equal(AliceId, service.GetPlayersToDelete());
    }

    [Fact]
    public void DeletePlayer_UnknownPlayer_ReturnsFalse()
    {
        // Arrange
        PlayerService service = new();

        // Act
        bool deleted = service.DeletePlayer("missing");

        // Assert
        Assert.False(deleted);
        Assert.Empty(service.GetPlayersToDelete());
    }

    [Fact]
    public void AddPlayer_AfterQueuedDelete_CancelsPendingDelete()
    {
        // Arrange
        PlayerService service = new();
        service.AddPlayer(new Player("alice", 100));
        service.DeletePlayer("alice");

        // Act
        bool added = service.AddPlayer(new Player("alice", 100));

        // Assert
        Assert.True(added);
        Assert.Empty(service.GetPlayersToDelete());
    }

    [Fact]
    public void GetPlayersToDelete_DoesNotExposeActivePlayers()
    {
        // Arrange
        PlayerService service = new();
        service.AddPlayer(new Player("alice", 100));
        service.AddPlayer(new Player("bob", 100));
        service.DeletePlayer("alice");

        // Act
        IReadOnlyList<string> pending = service.GetPlayersToDelete();

        // Assert
        Assert.Single(pending);
        Assert.Contains("alice", pending);
        Assert.DoesNotContain("bob", pending);
    }

    [Fact]
    public void AcknowledgePlayerDeletes_RemovesOnlyAcknowledgedIds()
    {
        // Arrange
        PlayerService service = new();
        service.AddPlayer(new Player("alice", 100));
        service.AddPlayer(new Player("bob", 100));
        service.DeletePlayer("alice");
        service.DeletePlayer("bob");

        // Act
        service.AcknowledgePlayerDeletes(["alice"]);

        // Assert
        Assert.Equal(BobId, service.GetPlayersToDelete());
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(-5, 42)]
    [InlineData(0, 0)]
    public void UpdatePlayerPosition_ExistingPlayer_UpdatesCoordinates(int x, int y)
    {
        // Arrange
        PlayerService service = new();
        service.AddPlayer(new Player("alice", 100));

        // Act
        bool updated = service.UpdatePlayerPosition("alice", x, y);
        Player? player = service.GetPlayer("alice");

        // Assert
        Assert.True(updated);
        Assert.NotNull(player);
        Assert.Equal(x, player.Location_X);
        Assert.Equal(y, player.Location_Y);
    }

    [Fact]
    public void UpdatePlayerPosition_UnknownPlayer_ReturnsFalse()
    {
        // Arrange
        PlayerService service = new();

        // Act
        bool updated = service.UpdatePlayerPosition("missing", 1, 2);

        // Assert
        Assert.False(updated);
    }

    [Fact]
    public void GetAllPlayers_ReturnsIndependentClones()
    {
        // Arrange
        PlayerService service = new();
        service.AddPlayer(new Player("alice", 100));
        service.AddPlayer(new Player("bob", 50));

        // Act
        IReadOnlyList<Player> snapshot = service.GetAllPlayers();
        snapshot[0].Location_X = 777;

        // Assert
        Assert.Equal(2, snapshot.Count);
        Assert.Equal(0, service.GetPlayer("alice")!.Location_X);
    }

    [Fact]
    public void UpdatePlayerPosition_UnderConcurrentWrites_KeepsLastValueFinite()
    {
        // Arrange
        PlayerService service = new();
        service.AddPlayer(new Player("alice", 100));

        // Act
        Parallel.For(0, 500, i => service.UpdatePlayerPosition("alice", i, -i));

        // Assert
        Player player = Assert.IsType<Player>(service.GetPlayer("alice"));
        Assert.InRange(player.Location_X, 0, 499);
        Assert.InRange(player.Location_Y, -499, 0);
    }
}
