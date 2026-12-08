using Test_LR1.Models;

namespace Test_LR1.Services
{
    /// <summary>
    /// Периодически переносит оперативное состояние игроков в БД. Ошибки
    /// доступности БД не должны останавливать приложение, поэтому сервис
    /// логирует их и повторяет попытку с экспоненциальной задержкой.
    /// </summary>
    public class PlayerFlushService : BackgroundService
    {
        private static readonly TimeSpan NormalInterval = TimeSpan.FromSeconds(5);
        private static readonly TimeSpan MaxFailureInterval = TimeSpan.FromSeconds(60);

        private readonly IPlayerService _players;
        private readonly IServiceScopeFactory _scope;
        private readonly ILogger<PlayerFlushService> _logger;

        public PlayerFlushService(
            IPlayerService players,
            IServiceScopeFactory scope,
            ILogger<PlayerFlushService> logger)
        {
            _players = players;
            _scope = scope;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            int consecutiveFailures = 0;

            try
            {
                while (!stoppingToken.IsCancellationRequested)
                {
                    TimeSpan delay = consecutiveFailures == 0
                        ? NormalInterval
                        : TimeSpan.FromSeconds(Math.Min(
                            MaxFailureInterval.TotalSeconds,
                            NormalInterval.TotalSeconds * Math.Pow(2, consecutiveFailures)));

                    await Task.Delay(delay, stoppingToken);

                    try
                    {
                        await Flush(stoppingToken);
                        consecutiveFailures = 0;
                    }
                    catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                    {
                        break;
                    }
                    catch (Exception ex)
                    {
                        consecutiveFailures++;
                        TimeSpan retryIn = TimeSpan.FromSeconds(Math.Min(
                            MaxFailureInterval.TotalSeconds,
                            NormalInterval.TotalSeconds * Math.Pow(2, consecutiveFailures)));

                        _logger.LogWarning(
                            ex,
                            "Не удалось сохранить состояние игроков в БД. Повтор через {RetrySeconds:F0} с.",
                            retryIn.TotalSeconds);
                    }
                }
            }
            catch (OperationCanceledException)
            {
                // Штатная остановка приложения.
            }
        }

        private async Task Flush(CancellationToken cancellationToken)
        {
            IReadOnlyList<Player> players = _players.GetAllPlayers();
            IReadOnlyList<string> playersToDelete = _players.GetPlayersToDelete();

            if (players.Count == 0 && playersToDelete.Count == 0)
            {
                return;
            }

            using IServiceScope scope = _scope.CreateScope();
            IPlayerRepository repository = scope.ServiceProvider.GetRequiredService<IPlayerRepository>();

            if (players.Count > 0)
            {
                await repository.PushDB(players, cancellationToken);
            }

            if (playersToDelete.Count > 0)
            {
                await repository.DeletePlayers(playersToDelete, cancellationToken);
                _players.AcknowledgePlayerDeletes(playersToDelete);
            }
        }
    }
}
