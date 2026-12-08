using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Test_LR1.Models;
using Test_LR1.Services;

namespace Test_LR1.Tests;

public sealed class PlayerFlushServiceTests
{
    private static readonly string[] AliceId = ["alice"];

    [Fact]
    public async Task Flush_WithNoPlayers_DoesNotCreateDatabaseScope()
    {
        // Arrange
        PlayerService players = new();
        var repository = new Mock<IPlayerRepository>();
        FakeScopeFactory scopeFactory = new(repository.Object);
        PlayerFlushService service = new(players, scopeFactory, NullLogger<PlayerFlushService>.Instance);

        // Act
        await InvokeFlushAsync(service);

        // Assert
        Assert.Equal(0, scopeFactory.CreatedScopes);
        repository.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Flush_WithActivePlayers_PushesSnapshot()
    {
        // Arrange
        PlayerService players = new();
        players.AddPlayer(new Player("alice", 100) { Location_X = 5, Location_Y = 6 });
        var repository = new Mock<IPlayerRepository>();
        IReadOnlyList<Player>? pushed = null;
        repository
            .Setup(item => item.PushDB(It.IsAny<IReadOnlyList<Player>>(), It.IsAny<CancellationToken>()))
            .Callback<IReadOnlyList<Player>, CancellationToken>((list, _) => pushed = list)
            .Returns(Task.CompletedTask);

        FakeScopeFactory scopeFactory = new(repository.Object);
        PlayerFlushService service = new(players, scopeFactory, NullLogger<PlayerFlushService>.Instance);

        // Act
        await InvokeFlushAsync(service);

        // Assert
        Assert.NotNull(pushed);
        Player player = Assert.Single(pushed);
        Assert.Equal("alice", player.UserId);
        Assert.Equal(5, player.Location_X);
        repository.Verify(
            item => item.DeletePlayers(It.IsAny<IReadOnlyList<string>>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task Flush_WithPendingDeletes_DeletesAndAcknowledgesQueue()
    {
        // Arrange
        PlayerService players = new();
        players.AddPlayer(new Player("alice", 100));
        players.DeletePlayer("alice");

        var repository = new Mock<IPlayerRepository>();
        IReadOnlyList<string>? deleted = null;
        repository
            .Setup(item => item.DeletePlayers(It.IsAny<IReadOnlyList<string>>(), It.IsAny<CancellationToken>()))
            .Callback<IReadOnlyList<string>, CancellationToken>((ids, _) => deleted = ids)
            .Returns(Task.CompletedTask);

        FakeScopeFactory scopeFactory = new(repository.Object);
        PlayerFlushService service = new(players, scopeFactory, NullLogger<PlayerFlushService>.Instance);

        // Act
        await InvokeFlushAsync(service);

        // Assert
        Assert.NotNull(deleted);
        Assert.Equal(AliceId, deleted);
        Assert.Empty(players.GetPlayersToDelete());
        repository.Verify(
            item => item.PushDB(It.IsAny<IReadOnlyList<Player>>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    private static async Task InvokeFlushAsync(PlayerFlushService service)
    {
        MethodInfo? method = typeof(PlayerFlushService).GetMethod(
            "Flush",
            BindingFlags.Instance | BindingFlags.NonPublic);

        Assert.NotNull(method);
        Task task = Assert.IsType<Task>(method.Invoke(service, [CancellationToken.None]), exactMatch: false);
        await task;
    }

    private sealed class FakeScopeFactory : IServiceScopeFactory
    {
        private readonly IPlayerRepository _repository;

        public FakeScopeFactory(IPlayerRepository repository)
        {
            _repository = repository;
        }

        public int CreatedScopes { get; private set; }

        public IServiceScope CreateScope()
        {
            CreatedScopes++;
            return new FakeScope(new FakeServiceProvider(_repository));
        }
    }

    private sealed class FakeScope : IServiceScope
    {
        public FakeScope(IServiceProvider serviceProvider)
        {
            ServiceProvider = serviceProvider;
        }

        public IServiceProvider ServiceProvider { get; }

        public void Dispose()
        {
        }
    }

    private sealed class FakeServiceProvider : IServiceProvider
    {
        private readonly IPlayerRepository _repository;

        public FakeServiceProvider(IPlayerRepository repository)
        {
            _repository = repository;
        }

        public object? GetService(Type serviceType)
            => serviceType == typeof(IPlayerRepository) ? _repository : null;
    }
}
