using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using System.Data;
using System.Diagnostics;
using Test_LR1.Data;
using Test_LR1.Models;
using Test_LR1.Services;

namespace Test_LR1.Hubs
{
    [Authorize]
    public class MouseControllerHub : Hub
    {
        private IPlayerService _playerService;
        private IServiceScopeFactory _scope;

        public MouseControllerHub(IPlayerService playerService, IServiceScopeFactory scope)
        {
            _playerService = playerService; 
            _scope = scope;
        }
        public async Task SendMousePosition(string userId, double x, double y)
        {
            await Clients.All.SendAsync("ReceiveMousePosition", userId, x, y);
        }

        public async Task SendMouseClick(string userId, string action, double x, double y)
        {
            // action: "mousedown" или "mouseup"
            await Clients.All.SendAsync("ReceiveMouseClick", userId, action, x, y);
        }

        public override Task OnConnectedAsync()
        {
            var scope = _scope.CreateScope();
            ApplicationDbContext _db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            if(Context.User?.Identity?.Name is null) throw new ArgumentNullException(); 
            Player? user = _db.Players.Where(p => string.Equals(p.UserId, Context.User.Identity.Name)).FirstOrDefault();
            string userName;
            if (user is not null)
            {
                userName = user.UserId;
                _playerService.AddPlayer(user.Clone());
            }
            else
            {
                userName = Context.User!.Identity!.Name;
                _playerService.AddPlayer(new Player(userName, 100));
            }
            Clients.Caller.SendAsync("NewUserName", userName);
            return base.OnConnectedAsync();
        }
    }
}
