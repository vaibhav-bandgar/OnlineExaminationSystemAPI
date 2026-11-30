namespace OnlineExaminationSystemAPI.Model.Auth.Login
{
    public class LoginRequest
    {
        public string Email { get; set; }
        public string Password { get; set; }
        public string deviceId { get; set; } = string.Empty;
        public string deviceName { get; set; } = string.Empty;
    }
    public class Forgotpasswordmailsend
    {
        public string Email { get; set; }
        public string code { get; set; } = string.Empty;
        public string newPassword { get; set; } = string.Empty;

    }
}
