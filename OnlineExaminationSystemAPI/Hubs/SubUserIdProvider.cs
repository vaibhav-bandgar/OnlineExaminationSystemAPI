using Microsoft.AspNetCore.SignalR;
using System.Security.Claims;

namespace OnlineExaminationSystemAPI.Hubs
{
    public class SubUserIdProvider : IUserIdProvider
    {
        public string? GetUserId(HubConnectionContext connection) =>
        connection.User?.FindFirst("sub")?.Value
        ?? connection.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
    }
}
