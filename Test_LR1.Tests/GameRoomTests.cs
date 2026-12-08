using Test_LR1.Game;

namespace Test_LR1.Tests;

public sealed class GameRoomTests
{
    [Theory]
    [InlineData(2.9, "countdown")]
    [InlineData(3.2, "racing")]
    public void Update_CountdownTimer_TransitionsBetweenCountdownAndRacing(
        double elapsedSeconds,
        string expectedPhase)
    {
        // Arrange
        GameRoom room = GameTestHelper.CreateRoom();
        room.TryAddRacer("p1", "Alice", out _);

        // Act
        GameTestHelper.Advance(room, elapsedSeconds);
        GameSnapshotDto snapshot = room.CreateSnapshot(elapsedSeconds);

        // Assert
        Assert.Equal(expectedPhase, snapshot.Phase);
    }

    [Fact]
    public void Update_WithNoPlayers_DoesNotAdvanceCountdown()
    {
        // Arrange
        GameRoom room = GameTestHelper.CreateRoom();
        GameSnapshotDto before = room.CreateSnapshot(0);

        // Act
        room.Update(10);
        GameSnapshotDto after = room.CreateSnapshot(0);

        // Assert
        Assert.Equal("countdown", before.Phase);
        Assert.Equal(before.Timer, after.Timer);
        Assert.Empty(after.Players);
    }

    [Fact]
    public void Collision_WhenLivesRemain_StopsCarAndDestroysObstacle()
    {
        // Arrange
        GameRoom room = GameTestHelper.CreateRoom();
        room.TryAddRacer("p1", "Alice", out _);
        GameTestHelper.Advance(room, 3.2);

        // Act
        GameSnapshotDto snapshot = GameTestHelper.DriveIntoObstacles(
            room,
            "p1",
            player => player.Lives < 3);
        PlayerSnapshotDto player = GameTestHelper.Player(snapshot, "p1");

        // Assert
        Assert.True(player.Alive);
        Assert.Equal(2, player.Lives);
        Assert.Equal(0, player.Speed);
        Assert.NotEmpty(snapshot.DestroyedObstacles);
        Assert.Equal("racing", snapshot.Phase);
    }

    [Fact]
    public void Collision_WhenLastLifeIsLost_EntersRoundOverAndResetsNextRound()
    {
        // Arrange
        GameRoom room = GameTestHelper.CreateRoom();
        room.TryAddRacer("p1", "Alice", out _);
        room.TryAddRacer("p2", "Bob", out _);
        GameTestHelper.Advance(room, 3.2);

        // Act
        GameSnapshotDto afterDeath = GameTestHelper.DriveIntoObstacles(
            room,
            "p1",
            player => !player.Alive);
        PlayerSnapshotDto dead = GameTestHelper.Player(afterDeath, "p1");
        PlayerSnapshotDto alive = GameTestHelper.Player(afterDeath, "p2");

        // Assert
        Assert.False(dead.Alive);
        Assert.Equal(0, dead.Lives);
        Assert.True(alive.Alive);
        Assert.Equal(1, afterDeath.AliveCount);
        Assert.Equal("roundover", afterDeath.Phase);

        // Act: итоги и новый заезд
        GameTestHelper.Advance(room, 5.1);
        GameSnapshotDto newCountdown = room.CreateSnapshot(0);

        // Assert: жизни, позиции и раунд сброшены
        Assert.Equal("countdown", newCountdown.Phase);
        Assert.Equal(2, newCountdown.RoundNumber);
        Assert.Equal(2, newCountdown.AliveCount);
        Assert.All(newCountdown.Players, player => Assert.Equal(3, player.Lives));
        Assert.Empty(newCountdown.DestroyedObstacles);

        // Act: новый отсчёт завершён
        GameTestHelper.Advance(room, 3.2);
        GameSnapshotDto newRace = room.CreateSnapshot(0);

        // Assert
        Assert.Equal("racing", newRace.Phase);
        Assert.Equal(2, newRace.RoundNumber);
    }

    [Fact]
    public void DriveOffRoad_ReturnsCarToNearestFreeLaneWithoutLosingLife()
    {
        // Arrange
        WorldConfig config = GameTestHelper.Config();
        GameRoom room = GameTestHelper.CreateRoom();
        room.TryAddRacer("p1", "Alice", out _);
        GameTestHelper.Advance(room, 3.2);

        // Act
        PlayerSnapshotDto player = GameTestHelper.DriveOffRoad(room, "p1");
        double laneCenter = GameTestHelper.NearestLaneCenter(player, config);

        // Assert
        Assert.Equal(3, player.Lives);
        Assert.True(player.Alive);
        Assert.Equal(0, player.Speed);
        Assert.InRange(Math.Abs(player.X - laneCenter), 0, 0.001);
        Assert.InRange(Math.Abs(player.Angle - config.RoadAngle(player.Y)), 0, 0.001);
    }

    [Fact]
    public void TryAddRacer_WithTenPlayers_RejectsEleventh()
    {
        // Arrange
        GameRoom room = GameTestHelper.CreateRoom();

        // Act
        for (int index = 1; index <= 10; index++)
        {
            bool added = room.TryAddRacer($"p{index}", $"Player {index}", out _);
            Assert.True(added);
        }

        bool eleventh = room.TryAddRacer("p11", "Player 11", out _);
        GameSnapshotDto snapshot = room.CreateSnapshot(0);

        // Assert
        Assert.False(eleventh);
        Assert.Equal(10, snapshot.Players.Length);
    }

    [Fact]
    public void SetInput_WithNaNSteer_KeepsRaceStateFinite()
    {
        // Arrange
        GameRoom room = GameTestHelper.CreateRoom();
        room.TryAddRacer("p1", "Alice", out _);
        GameTestHelper.Advance(room, 3.2);

        // Act
        room.SetInput("p1", new InputDto
        {
            Throttle = true,
            Brake = false,
            Steer = double.NaN
        });
        room.Update(0.1);
        PlayerSnapshotDto player = GameTestHelper.Player(room.CreateSnapshot(0), "p1");

        // Assert
        Assert.True(double.IsFinite(player.X));
        Assert.True(double.IsFinite(player.Y));
        Assert.True(double.IsFinite(player.Angle));
        Assert.True(double.IsFinite(player.Speed));
    }

    [Fact]
    public void RemoveLastRacer_LeavesRoomEmpty()
    {
        // Arrange
        GameRoom room = GameTestHelper.CreateRoom();
        room.TryAddRacer("p1", "Alice", out _);

        // Act
        bool removed = room.TryRemoveRacer("p1");

        // Assert
        Assert.True(removed);
        Assert.Equal(0, room.Count);
        Assert.Empty(room.CreateSnapshot(0).Players);
    }

    [Fact]
    public void RemoveUnknownRacer_ReturnsFalse()
    {
        // Arrange
        GameRoom room = GameTestHelper.CreateRoom();

        // Act
        bool removed = room.TryRemoveRacer("missing");

        // Assert
        Assert.False(removed);
    }
}
