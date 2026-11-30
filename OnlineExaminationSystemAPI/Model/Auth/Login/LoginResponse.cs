namespace OnlineExaminationSystemAPI.Model.Auth.Login
{
    public class LoginResponse
    {
        public bool success { get; set; }
        public string? errorMessage { get; set; }
        public string AccessToken { get; set; }
        public string RefreshToken { get; set; }
        public string Role { get; set; }
        public string FullName { get; set; }
        public string? Data { get; set; } = string.Empty;
    }
}
