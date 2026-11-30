namespace OnlineExaminationSystemAPI.Model.Auth.RefreshToken
{
    public class RefreshRequest
    {
        public string RefreshToken { get; set; }
        public string deviceId { get; set; }
        public string deviceName { get; set; }
    }
    public class RefreshRequestDataForLogout
    {
        public string RefreshToken { get; set; }
    }
}
