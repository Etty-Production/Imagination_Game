using Microsoft.EntityFrameworkCore;
using Test_LR1.Data;
using Test_LR1.Models;

namespace Test_LR1.Services
{
    /// <summary>
    /// Репозиторий не скрывает ошибки БД: исключения пробрасываются в
    /// PlayerFlushService, который логирует их и повторяет операцию.
    /// </summary>
    public class PlayerRepositoryPostgress : IPlayerRepository
    {
        private const int DeleteBatchSize = 500;

        private readonly ApplicationDbContext _context;
        private readonly ILogger<PlayerRepositoryPostgress> _logger;

        public PlayerRepositoryPostgress(
            ApplicationDbContext context,
            ILogger<PlayerRepositoryPostgress> logger)
        {
            _context = context;
            _logger = logger;
        }

        public async Task<IReadOnlyList<Player>> GetFromDB(CancellationToken ct = default)
        {
            return await _context.Players
                .AsNoTracking()
                .ToListAsync(ct);
        }

        public async Task PushDB(IReadOnlyList<Player> players, CancellationToken ct = default)
        {
            if (players.Count == 0)
            {
                return;
            }

            ct.ThrowIfCancellationRequested();

            string[] ids = players
                .Select(player => player.UserId)
                .Distinct(StringComparer.Ordinal)
                .ToArray();

            Dictionary<string, Player> existingPlayers = await _context.Players
                .Where(player => ids.Contains(player.UserId))
                .ToDictionaryAsync(player => player.UserId, ct);

            var toAdd = new List<Player>();

            foreach (Player record in players)
            {
                if (existingPlayers.TryGetValue(record.UserId, out Player? stored))
                {
                    stored.Location_X = record.Location_X;
                    stored.Location_Y = record.Location_Y;
                    stored.HP = record.HP;
                    stored.IsActive = record.IsActive;
                }
                else
                {
                    toAdd.Add(record);
                }
            }

            if (toAdd.Count > 0)
            {
                await _context.Players.AddRangeAsync(toAdd, ct);
            }

            await _context.SaveChangesAsync(ct);
            _logger.LogDebug("Сохранено игроков: {Count}", players.Count);
        }

        public async Task DeletePlayers(IReadOnlyList<string> playersId, CancellationToken ct = default)
        {
            if (playersId.Count == 0)
            {
                return;
            }

            ct.ThrowIfCancellationRequested();

            string[] ids = playersId
                .Where(id => !string.IsNullOrWhiteSpace(id))
                .Distinct(StringComparer.Ordinal)
                .ToArray();

            // Разбиение защищает от слишком большого списка параметров
            // в одном SQL-запросе.
            foreach (string[] chunk in ids.Chunk(DeleteBatchSize))
            {
                await _context.Players
                    .Where(player => chunk.Contains(player.UserId))
                    .ExecuteDeleteAsync(ct);
            }

            _logger.LogDebug("Удалено игроков: {Count}", ids.Length);
        }
    }
}
