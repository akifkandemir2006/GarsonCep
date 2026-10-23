using Microsoft.AspNetCore.SignalR;

namespace GarsonCep.API.Hubs
{
    public class OrderHub : Hub
    {
        // Mutfak / Baristanın veya Garsonun kanala katılması
        public async Task JoinGroup(string groupName)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, groupName);
        }
    }
}