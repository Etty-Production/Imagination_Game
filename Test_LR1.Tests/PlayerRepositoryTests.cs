using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Test_LR1.Data;
using Test_LR1.Models;
using Test_LR1.Services;

namespace Test_LR1.Tests;

public sealed class PlayerRepositoryTests
{
    private static readonly string[] BobId = ["bob"];

    private static SqliteTestDatabase CreateDatabase() => new();

    [Fact]
    public async Task PushDB_NewPlayers_InsertsRows()
    {
        // Arrange
        await using SqliteTestDatabase database = CreateDatabase();
        await using ApplicationDbContext context = database.CreateContext();
        PlayerRepositoryPostgress repository = new(context, NullLogger<PlayerRepositoryPostgress>.Instance);
        Player[] players =
        [
            new("alice", 100) { Location_X = 10, Location_Y = 20 },
            new("bob", 50) { Location_X = -5, Location_Y = 7 }
        ];

        // Act
        await repository.PushDB(players);

        // Assert
        await using ApplicationDbContext assertionContext = database.CreateContext();
        List<Player> stored = await assertionContext.Players.OrderBy(player => player.UserId).ToListAsync();
        Assert.Equal(2, stored.Count);
        Assert.Equal(10, stored[0].Location_X);
        Assert.Equal(20, stored[0].Location_Y);
        Assert.Equal(100, stored[0].HP);
    }

    [Theory]
    [InlineData(11, 22, 80)]
    [InlineData(-3, 0, 1)]
    [InlineData(0, 0, 0)]
    public async Task PushDB_ExistingPlayer_UpdatesMutableFields(int x, int y, int hp)
    {
        // Arrange
        await using SqliteTestDatabase database = CreateDatabase();
        await using (ApplicationDbContext seedContext = database.CreateContext())
        {
            seedContext.Players.Add(new Player("alice", 100) { Location_X = 1, Location_Y = 1 });
            await seedContext.SaveChangesAsync();
        }

        await using ApplicationDbContext context = database.CreateContext();
        PlayerRepositoryPostgress repository = new(context, NullLogger<PlayerRepositoryPostgress>.Instance);
        Player updated = new("alice", hp)
        {
            Location_X = x,
            Location_Y = y,
            IsActive = false
        };

        // Act
        await repository.PushDB([updated]);

        // Assert
        await using ApplicationDbContext assertionContext = database.CreateContext();
        Player stored = await assertionContext.Players.SingleAsync(player => player.UserId == "alice");
        Assert.Equal(x, stored.Location_X);
        Assert.Equal(y, stored.Location_Y);
        Assert.Equal(hp, stored.HP);
        Assert.False(stored.IsActive);
    }

    [Fact]
    public async Task PushDB_EmptyCollection_DoesNotThrow()
    {
        // Arrange
        await using SqliteTestDatabase database = CreateDatabase();
        await using ApplicationDbContext context = database.CreateContext();
        PlayerRepositoryPostgress repository = new(context, NullLogger<PlayerRepositoryPostgress>.Instance);

        // Act & Assert
        Exception? exception = await Record.ExceptionAsync(() => repository.PushDB([]));
        Assert.Null(exception);
    }

    [Fact]
    public async Task PushDB_CancelledToken_ThrowsOperationCanceledException()
    {
        // Arrange
        await using SqliteTestDatabase database = CreateDatabase();
        await using ApplicationDbContext context = database.CreateContext();
        PlayerRepositoryPostgress repository = new(context, NullLogger<PlayerRepositoryPostgress>.Instance);
        using CancellationTokenSource cts = new();
        cts.Cancel();

        // Act & Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            repository.PushDB([new Player("alice", 100)], cts.Token));
    }

    [Fact]
    public async Task DeletePlayers_RemovesRequestedRowsOnly()
    {
        // Arrange
        await using SqliteTestDatabase database = CreateDatabase();
        await using (ApplicationDbContext seedContext = database.CreateContext())
        {
            seedContext.Players.AddRange(
                new Player("alice", 100),
                new Player("bob", 100),
                new Player("carol", 100));
            await seedContext.SaveChangesAsync();
        }

        await using ApplicationDbContext context = database.CreateContext();
        PlayerRepositoryPostgress repository = new(context, NullLogger<PlayerRepositoryPostgress>.Instance);

        // Act
        await repository.DeletePlayers(["alice", "carol", "missing"]);

        // Assert
        await using ApplicationDbContext assertionContext = database.CreateContext();
        List<string> remaining = await assertionContext.Players
            .Select(player => player.UserId)
            .ToListAsync();
        Assert.Equal(BobId, remaining);
    }

    [Fact]
    public async Task DeletePlayers_EmptyCollection_DoesNotThrow()
    {
        // Arrange
        await using SqliteTestDatabase database = CreateDatabase();
        await using ApplicationDbContext context = database.CreateContext();
        PlayerRepositoryPostgress repository = new(context, NullLogger<PlayerRepositoryPostgress>.Instance);

        // Act & Assert
        Exception? exception = await Record.ExceptionAsync(() => repository.DeletePlayers([]));
        Assert.Null(exception);
    }

    [Fact]
    public async Task GetFromDB_ReturnsAllPlayers()
    {
        // Arrange
        await using SqliteTestDatabase database = CreateDatabase();
        await using (ApplicationDbContext seedContext = database.CreateContext())
        {
            seedContext.Players.AddRange(new Player("alice", 100), new Player("bob", 50));
            await seedContext.SaveChangesAsync();
        }

        await using ApplicationDbContext context = database.CreateContext();
        PlayerRepositoryPostgress repository = new(context, NullLogger<PlayerRepositoryPostgress>.Instance);

        // Act
        IReadOnlyList<Player> players = await repository.GetFromDB();

        // Assert
        Assert.Equal(2, players.Count);
        Assert.Contains(players, player => player.UserId == "alice");
        Assert.Contains(players, player => player.UserId == "bob");
    }

    private sealed class SqliteTestDatabase : IAsyncDisposable
    {
        private readonly SqliteConnection _connection;
        private readonly DbContextOptions<ApplicationDbContext> _options;

        public SqliteTestDatabase()
        {
            _connection = new SqliteConnection("Data Source=:memory:");
            _connection.Open();
            _options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseSqlite(_connection)
                .Options;

            using ApplicationDbContext context = CreateContext();
            context.Database.EnsureCreated();
        }

        public ApplicationDbContext CreateContext() => new(_options);

        public async ValueTask DisposeAsync()
        {
            await _connection.DisposeAsync();
        }
    }
}

