using Test_LR1.Models;

namespace Test_LR1.Services
{
    /// <summary>
    /// Потокобезопасное оперативное состояние игроков. Доступ к словарю и
    /// мутабельным записям Player сериализуется одним lock-ом, поэтому
    /// чтение/запись координат и HP не могут пересечься.
    /// </summary>
    public class PlayerService : IPlayerService
    {
        private readonly object _gate = new();
        private readonly Dictionary<string, Player> _players = new(StringComparer.Ordinal);
        private readonly HashSet<string> _pendingDeletes = new(StringComparer.Ordinal);
        private readonly Dictionary<string, HashSet<string>> _connections = new(StringComparer.Ordinal);

        public bool AddPlayer(Player item)
        {
            if (item is null || !Player.TestUserId(item.UserId))
            {
                return false;
            }

            lock (_gate)
            {
                if (_players.ContainsKey(item.UserId))
                {
                    return false;
                }

                _players[item.UserId] = item.Clone();
                _pendingDeletes.Remove(item.UserId);
                return true;
            }
        }

        public bool AddConnection(string userId, string connectionId)
        {
            if (!Player.TestUserId(userId) || string.IsNullOrWhiteSpace(connectionId))
            {
                return false;
            }

            lock (_gate)
            {
                if (!_connections.TryGetValue(userId, out HashSet<string>? sessions))
                {
                    sessions = new HashSet<string>(StringComparer.Ordinal);
                    _connections[userId] = sessions;
                }

                sessions.Add(connectionId);
                return sessions.Count == 1;
            }
        }

        public bool RemoveConnection(string userId, string connectionId)
        {
            if (!Player.TestUserId(userId) || string.IsNullOrWhiteSpace(connectionId))
            {
                return false;
            }

            lock (_gate)
            {
                if (!_connections.TryGetValue(userId, out HashSet<string>? sessions))
                {
                    // Если учёт соединений потерян, безопаснее удалить игрока,
                    // чем оставить вечную запись в памяти и БД.
                    return true;
                }

                sessions.Remove(connectionId);
                if (sessions.Count == 0)
                {
                    _connections.Remove(userId);
                    return true;
                }

                return false;
            }
        }

        public Player? GetPlayer(string userId)
        {
            if (!Player.TestUserId(userId))
            {
                return null;
            }

            lock (_gate)
            {
                return _players.TryGetValue(userId, out Player? player)
                    ? player.Clone()
                    : null;
            }
        }

        public bool DeletePlayer(string userId)
        {
            if (!Player.TestUserId(userId))
            {
                return false;
            }

            lock (_gate)
            {
                if (!_players.Remove(userId))
                {
                    return false;
                }

                _pendingDeletes.Add(userId);
                return true;
            }
        }

        public IReadOnlyList<Player> GetAllPlayers()
        {
            lock (_gate)
            {
                return _players.Values.Select(player => player.Clone()).ToArray();
            }
        }

        public IReadOnlyList<string> GetPlayersToDelete()
        {
            lock (_gate)
            {
                // Если игрок успел переподключиться, удаление из БД отменяется.
                return _pendingDeletes
                    .Where(userId => !_players.ContainsKey(userId))
                    .ToArray();
            }
        }

        public void AcknowledgePlayerDeletes(IEnumerable<string> userIds)
        {
            if (userIds is null)
            {
                return;
            }

            lock (_gate)
            {
                foreach (string userId in userIds)
                {
                    _pendingDeletes.Remove(userId);
                }
            }
        }

        public bool UpdatePlayerPosition(string userId, int x, int y)
        {
            if (!Player.TestUserId(userId))
            {
                return false;
            }

            lock (_gate)
            {
                if (!_players.TryGetValue(userId, out Player? player))
                {
                    return false;
                }

                player.Location_X = x;
                player.Location_Y = y;
                return true;
            }
        }
    }
}
