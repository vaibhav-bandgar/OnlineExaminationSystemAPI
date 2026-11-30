using OnlineExaminationSystemAPI.Model.Auth.RefreshToken;
using Org.BouncyCastle.Asn1.Ocsp;

namespace OnlineExaminationSystem.Server.Interfaces
{
    public interface IRefreshTokenRepository
    {
        Task StoreAsync(int userId, string token, DateTime expiresAt, string deviceId="", string deviceName="");
        Task<RefreshTokenDto?> GetValidTokenAsync(string token);
        Task RevokeAsync(string token);
        Task<bool> Createorsaveotpintodb(int UserId,string otp);
        Task<bool> ResetUpdatepassword(int UserId,string newPassword);
        Task<bool> Verifyintodb(int UserId,string otp);

        Task RevokeByUserIdAsync(int UserId);
        Task RevokeByUserIdAndDeviceIDAsync(int UserId,string deviceId = "");
        Task<ActiveDeviceData?> GetActiveUserByUserIdAsync(int UserId);
        Task<bool> CheckDeviceActiveOrNotByUserIdAsync(int UserId, string deviceId, string deviceName);
    }
}
