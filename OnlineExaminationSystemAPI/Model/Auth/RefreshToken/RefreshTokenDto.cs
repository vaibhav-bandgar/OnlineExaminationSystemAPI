using OnlineExaminationSystemAPI.Model.SuperAdmin;

namespace OnlineExaminationSystemAPI.Model.Auth.RefreshToken
{
    public class RefreshTokenDto
    {
        public Guid Id { get; set; }
        public int UserId { get; set; }
        public string Token { get; set; }
        public DateTime ExpiresAt { get; set; }
        public bool IsRevoked { get; set; }
    }
    public class ActiveDeviceSessionData
    {
        public int UserId { get; set; }
        public string DeviceId { get; set; }
        public string DeviceName { get; set; }
        public string? IpAddress { get; set; }
        public DateTime? LastActiveAt { get; set; }
        
    }
    public class ActiveDeviceData
    {
        public List<ActiveDeviceSessionData> ActiveUserList { get; set; } = new();
    }
}
