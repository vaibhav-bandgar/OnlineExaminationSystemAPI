using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;   // gives you IHubContext<>

namespace OnlineExaminationSystemAPI.Hubs
{
    [Authorize]
    public class NotificationHub : Hub
    {

    }
}
