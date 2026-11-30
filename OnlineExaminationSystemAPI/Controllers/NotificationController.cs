using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using OnlineExaminationSystemAPI.Hubs;



namespace OnlineExaminationSystemAPI.Controllers
{
    [ApiController]
    [Route("api/flash")]
    [Authorize(Roles = "SuperAdmin")] // change to your actual role name
    public class NotificationController : ControllerBase
    {

        private readonly IHubContext<NotificationHub> _hub;

        public NotificationController(IHubContext<NotificationHub> hub)
        {
            _hub = hub;
        }

        public record SendToUserRequest(string UserId, string Message, string? Title = null);
        public record SendToAllRequest(string Message, string? Title = null);

        [HttpPost("send-to-user")]
        public async Task<IActionResult> SendToUser(SendToUserRequest req)
        {
            try
            {

                //await _hub.Clients.User(req.UserId)
                //.SendAsync("ReceiveFlashMessage", req);

                await _hub.Clients.User(req.UserId)
                    .SendAsync("ReceiveFlashMessage", new { title = req.Title, message = req.Message });

                

                return Ok(new { IsSuccess = true , message = "Sent" });
            }
            catch(Exception ex)
            {
                return Ok(new { IsSuccess = false, message = "Fail to send", errormessage = ex.Message });
            }
            
        }
        [HttpPost("send-to-Specific-user")]
        public async Task<IActionResult> LogoutNotificationToSpecificUser(string userid, string message)
        {
            await _hub.Clients.User(userid)
                .SendAsync("LogOut", message);
            return Ok(new { message = "Sent" });
        }

        [HttpPost("send-to-all")]
        public async Task<IActionResult> SendToAll(SendToAllRequest req)
        {
            //await _hub.Clients.All
            //    .SendAsync("ReceiveFlashMessage", req.Message);

            await _hub.Clients.All
                    .SendAsync("ReceiveFlashMessage", new { title = req.Title, message = req.Message });
            return Ok(new { message = "Sent" });
        }

    }
}
