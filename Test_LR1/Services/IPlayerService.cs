using Test_LR1.Models;

namespace Test_LR1.Services
{
    public interface IPlayerService
    {
        /// <summary>Добавляет запись игрока в оперативное хранилище.</summary>
        public bool AddPlayer(Player item);

        /// <summary>Сохраняет соединение с игроком. Возвращает true для первого соединения.</summary>
        public bool AddConnection(string userId, string connectionId);

        /// <summary>Удаляет соединение. Возвращает true, если это было последнее соединение.</summary>
        public bool RemoveConnection(string userId, string connectionId);

        public bool UpdatePlayerPosition(string userId, int x, int y);

        public Player? GetPlayer(string userId);

        public bool DeletePlayer(string userId);

        /// <summary>
        /// Возвращает игроков, ожидающих удаления из БД. Очередь не очищается:
        /// подтверждение выполняется после успешного DeletePlayers.
        /// </summary>
        public IReadOnlyList<string> GetPlayersToDelete();

        /// <summary>Подтверждает успешное удаление записей из БД.</summary>
        public void AcknowledgePlayerDeletes(IEnumerable<string> userIds);

        public IReadOnlyList<Player> GetAllPlayers();
    }
}
