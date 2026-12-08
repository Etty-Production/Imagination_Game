using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Test_LR1.Data;
using Test_LR1.Models;
using Test_LR1.Services;

namespace Test_LR1.Hubs
{
    /// <summary>
    /// Legacy-хаб демонстрации курсора. Идентификатор игрока всегда берётся
    /// из аутентифицированного Context.User, а не из аргументов клиента.
    /// </summary>
    [Authorize]
    public class MouseControllerHub : Hub
    {
        private const int MinimumMouseIntervalMs = 25;
        private const int MinimumClickIntervalMs = 25;
        private const double MaximumCoordinate = 100_000d;

        private static readonly HashSet<string> AllowedClickActions = new(StringComparer.Ordinal)
        {
            "mousedown",
            "mouseup"
        };

        private readonly IPlayerService _playerService;
        private readonly IServiceScopeFactory _scope;
        private readonly ILogger<MouseControllerHub> _logger;

        public MouseControllerHub(
            IPlayerService playerService,
            IServiceScopeFactory scope,
            ILogger<MouseControllerHub> logger)
        {
            _playerService = playerService;
            _scope = scope;
            _logger = logger;
        }

        /// <summary>
        /// Совместимая сигнатура старого протокола. userId намеренно
        /// игнорируется: доверять идентификатору из сообщения нельзя.
        /// </summary>
        public Task SendMousePosition(string? userId, double x, double y)
            => SendMousePositionCoreAsync(x, y);

        private async Task SendMousePositionCoreAsync(double x, double y)
        {
            string? userId = Context.User?.Identity?.Name;
            if (string.IsNullOrWhiteSpace(userId)
                || !IsValidCoordinate(x, y)
                || !TryAccept("last-mouse-position", MinimumMouseIntervalMs))
            {
                return;
            }

            _playerService.UpdatePlayerPosition(userId, ToPosition(x), ToPosition(y));
            await Clients.All.SendAsync("ReceiveMousePosition", userId, x, y);
        }

        /// <summary>
        /// Совместимая сигнатура старого протокола. action проверяется по
        /// белому списку, а userId берётся из Context.User.
        /// </summary>
        public Task SendMouseClick(string? userId, string action, double x, double y)
            => SendMouseClickCoreAsync(action, x, y);

        private async Task SendMouseClickCoreAsync(string action, double x, double y)
        {
            string? userId = Context.User?.Identity?.Name;
            if (string.IsNullOrWhiteSpace(userId)
                || string.IsNullOrWhiteSpace(action)
                || !AllowedClickActions.Contains(action)
                || !IsValidCoordinate(x, y)
                || !TryAccept("last-mouse-click", MinimumClickIntervalMs))
            {
                return;
            }

            await Clients.All.SendAsync("ReceiveMouseClick", userId, action, x, y);
        }

        /// <summary>
        /// Старый клиент вызывал несуществующий метод. Оставляем безопасный
        /// no-op: имя пользователя уже известно серверу из cookie.
        /// </summary>
        public Task SendUserName(string? userName) => Task.CompletedTask;

        public override async Task OnConnectedAsync()
        {
            string? userId = Context.User?.Identity?.Name;
            if (string.IsNullOrWhiteSpace(userId))
            {
                Context.Abort();
                return;
            }

            bool firstConnection = _playerService.AddConnection(userId, Context.ConnectionId);
            if (firstConnection)
            {
                Player player = await LoadPlayerAsync(userId);
                _playerService.AddPlayer(player);
            }

            await Clients.Caller.SendAsync("NewUserName", userId);
            await base.OnConnectedAsync();
        }

        public override async Task OnDisconnectedAsync(Exception? exception)
        {
            string? userId = Context.User?.Identity?.Name;
            if (!string.IsNullOrWhiteSpace(userId)
                && _playerService.RemoveConnection(userId, Context.ConnectionId))
            {
                _playerService.DeletePlayer(userId);
                _logger.LogInformation("Игрок {UserId} удалён: закрыто последнее соединение.", userId);
            }

            await base.OnDisconnectedAsync(exception);
        }

        private async Task<Player> LoadPlayerAsync(string userId)
        {
            try
            {
                using IServiceScope scope = _scope.CreateScope();
                ApplicationDbContext db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

                Player? stored = await db.Players
                    .AsNoTracking()
                    .FirstOrDefaultAsync(player => player.UserId == userId);

                return stored?.Clone() ?? new Player(userId, 100);
            }
            catch (Exception ex)
            {
                // Если БД временно недоступна, игрок всё равно может подключиться
                // к демонстрационному хабу; состояние позже перезапишется flush-сервисом.
                _logger.LogWarning(
                    ex,
                    "Не удалось загрузить игрока {UserId} из БД, используется временное состояние.",
                    userId);

                return new Player(userId, 100);
            }
        }

        private bool TryAccept(string key, int minimumIntervalMs)
        {
            long now = Environment.TickCount64;
            if (Context.Items.TryGetValue(key, out object? stored)
                && stored is long last
                && now - last < minimumIntervalMs)
            {
                return false;
            }

            Context.Items[key] = now;
            return true;
        }

        private static bool IsValidCoordinate(double x, double y)
        {
            return double.IsFinite(x)
                && double.IsFinite(y)
                && Math.Abs(x) <= MaximumCoordinate
                && Math.Abs(y) <= MaximumCoordinate;
        }

        private static int ToPosition(double value)
        {
            return (int)Math.Round(Math.Clamp(value, -MaximumCoordinate, MaximumCoordinate));
        }
    }
}
