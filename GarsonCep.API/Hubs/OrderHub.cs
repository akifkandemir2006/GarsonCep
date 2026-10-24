using System.Threading.Tasks;
using Microsoft.AspNetCore.SignalR;

namespace GarsonCep.API.Hubs
{
    public class OrderHub : Hub
    {
        // İstemci bağlandığında otomatik tetiklenebilir (İsteğe bağlı loglama)
        public override async Task OnConnectedAsync()
        {
            // Örn: Console.WriteLine($"Client connected: {Context.ConnectionId}");
            await base.OnConnectedAsync();
        }

        // İstemci koptuğunda
        public override async Task OnDisconnectedAsync(System.Exception? exception)
        {
            await base.OnDisconnectedAsync(exception);
        }

        // İstemcinin belirli bir gruba (örn: "Mutfak") katılması için
        public async Task JoinGroup(string groupName)
        {
            if (!string.IsNullOrWhiteSpace(groupName))
            {
                await Groups.AddToGroupAsync(Context.ConnectionId, groupName);
            }
        }

        // İstemcinin gruptan çıkması için
        public async Task LeaveGroup(string groupName)
        {
            if (!string.IsNullOrWhiteSpace(groupName))
            {
                await Groups.RemoveFromGroupAsync(Context.ConnectionId, groupName);
            }
        }
    }
}