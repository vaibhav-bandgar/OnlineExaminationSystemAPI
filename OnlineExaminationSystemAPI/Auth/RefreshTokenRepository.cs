using Microsoft.Data.SqlClient;
using OnlineExaminationSystem.Server.Interfaces;
using OnlineExaminationSystem.Server.Model.Entities;
using OnlineExaminationSystemAPI.Model.Auth.RefreshToken;
using OnlineExaminationSystemAPI.Model.SuperAdmin;
using Org.BouncyCastle.Asn1.Ocsp;
using static System.Net.WebRequestMethods;

namespace OnlineExaminationSystemAPI.Auth
{
    public class RefreshTokenRepository : IRefreshTokenRepository
    {
        private readonly string _connectionString;

        public RefreshTokenRepository(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("ApplicationString");
        }

        public async Task StoreAsync(int userId, string token, DateTime expiresAt, string deviceId, string deviceName)
        {
            
            using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();

            const string query = @"INSERT INTO RefreshTokens (Id, UserId, Token, ExpiresAt, IsRevoked, CreatedAt, DeviceId, DeviceName, LastActiveAt) VALUES (@Id, @UserId, @Token, @ExpiresAt, 0, @CreatedAt, @DeviceId, @DeviceName, @LastActiveAt)";

            using var cmd = new SqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@Id", Guid.NewGuid());
            cmd.Parameters.AddWithValue("@UserId", userId);
            cmd.Parameters.AddWithValue("@Token", token);
            cmd.Parameters.AddWithValue("@ExpiresAt", expiresAt);
            cmd.Parameters.AddWithValue("@CreatedAt", DateTime.UtcNow);
            cmd.Parameters.AddWithValue("@DeviceId", deviceId);
            cmd.Parameters.AddWithValue("@DeviceName", deviceName);
            cmd.Parameters.AddWithValue("@LastActiveAt", DateTime.Now);

            await cmd.ExecuteNonQueryAsync();
        }
        public async Task UpdateTokenStoreAsync(int userId, string token, DateTime expiresAt, string deviceId, string deviceName)
        {
            
            using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();

            const string query = @"INSERT INTO RefreshTokens (Id, UserId, Token, ExpiresAt, IsRevoked, CreatedAt, DeviceId, DeviceName) VALUES (@Id, @UserId, @Token, @ExpiresAt, 0, @CreatedAt, @DeviceId, @DeviceName)";

            using var cmd = new SqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@Id", Guid.NewGuid());
            cmd.Parameters.AddWithValue("@UserId", userId);
            cmd.Parameters.AddWithValue("@Token", token);
            cmd.Parameters.AddWithValue("@ExpiresAt", expiresAt);
            cmd.Parameters.AddWithValue("@CreatedAt", DateTime.UtcNow);
            cmd.Parameters.AddWithValue("@DeviceId", deviceId);
            cmd.Parameters.AddWithValue("@DeviceName", deviceName);

            await cmd.ExecuteNonQueryAsync();
        }

        public async Task<RefreshTokenDto?> GetValidTokenAsync(string token)
        {
            using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();


            const string query = @" SELECT Id, UserId, Token, ExpiresAt, IsRevoked FROM RefreshTokens WHERE Token = @Token AND IsRevoked = 0 AND ExpiresAt > @Now";

            using var cmd = new SqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@Token", token);
            cmd.Parameters.AddWithValue("@Now", DateTime.UtcNow);

            using var reader = await cmd.ExecuteReaderAsync();

            if (await reader.ReadAsync())
            {
                return new RefreshTokenDto
                {
                    Id = reader.GetGuid(reader.GetOrdinal("Id")),
                    UserId = reader.GetInt32(reader.GetOrdinal("UserId")),   // was GetGuid
                    Token = reader.GetString(reader.GetOrdinal("Token")),
                    ExpiresAt = reader.GetDateTime(reader.GetOrdinal("ExpiresAt")),
                    IsRevoked = reader.GetBoolean(reader.GetOrdinal("IsRevoked"))
                };
            }

            return null;
        }

        public async Task RevokeAsync(string token)
        {
            using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();

            const string query = "UPDATE RefreshTokens SET IsRevoked = 1 WHERE Token = @Token";

            using var cmd = new SqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@Token", token);

            await cmd.ExecuteNonQueryAsync();
        }
        public async Task RevokeByUserIdAsync(int UserId)
        {
            try
            {
                int useridvalue = Convert.ToInt32(UserId);
                using var conn = new SqlConnection(_connectionString);
                await conn.OpenAsync();

                const string query = "UPDATE RefreshTokens SET IsRevoked = 1 WHERE UserId = @UserId and IsRevoked = 0";

                using var cmd = new SqlCommand(query, conn);
                cmd.Parameters.AddWithValue("@UserId", useridvalue);

                await cmd.ExecuteNonQueryAsync();
            }
            catch(Exception ex)
            {
                throw ex;
            }

            
        }
        public async Task RevokeByUserIdAndDeviceIDAsync(int UserId, string deviceId)
        {
            try
            {
                int useridvalue = Convert.ToInt32(UserId);

                if(useridvalue > 0 || useridvalue != null )
                {
                    using var conn = new SqlConnection(_connectionString);
                    await conn.OpenAsync();

                    const string query = "UPDATE RefreshTokens SET IsRevoked = 1 WHERE UserId = @UserId and IsRevoked = 0 and DeviceId = @DeviceId";

                    using var cmd = new SqlCommand(query, conn);
                    cmd.Parameters.AddWithValue("@UserId", useridvalue);
                    cmd.Parameters.AddWithValue("@DeviceId", deviceId);

                    await cmd.ExecuteNonQueryAsync();
                }
                else if(deviceId != null)
                {
                    using var conn = new SqlConnection(_connectionString);
                    await conn.OpenAsync();

                    const string query = "UPDATE RefreshTokens SET IsRevoked = 1 WHERE IsRevoked = 0 and DeviceId = @DeviceId";

                    using var cmd = new SqlCommand(query, conn);
                    cmd.Parameters.AddWithValue("@DeviceId", deviceId);

                    await cmd.ExecuteNonQueryAsync();
                }
                else if(deviceId == null)
                {
                    using var conn = new SqlConnection(_connectionString);
                    await conn.OpenAsync();

                    const string query = "UPDATE RefreshTokens SET IsRevoked = 1 WHERE IsRevoked = 0 and DeviceId = @DeviceId";

                    using var cmd = new SqlCommand(query, conn);
                    cmd.Parameters.AddWithValue("@DeviceId", DBNull.Value);

                    await cmd.ExecuteNonQueryAsync();
                }

                
            }
            catch(Exception ex)
            {
                throw ex;
            }

            
        }

        public async Task<ActiveDeviceData?> GetActiveUserByUserIdAsync(int UserId)
        {
            try
            {
                int useridvalue = Convert.ToInt32(UserId);
                using var conn = new SqlConnection(_connectionString);

                var ActiveUserData = new ActiveDeviceData();
                await conn.OpenAsync();

                const string query = "select UserId,DeviceId,DeviceName,isnull(IpAddress,'') IpAddress,LastActiveAt from RefreshTokens where IsRevoked = 0 and UserId = @UserId and ExpiresAt > @CurrentDateTime";

                using var cmd = new SqlCommand(query, conn);
                cmd.Parameters.AddWithValue("@UserId", useridvalue);
                cmd.Parameters.AddWithValue("@CurrentDateTime", DateTime.UtcNow);

                using var reader = await cmd.ExecuteReaderAsync();

                //if (await reader.ReadAsync())
                //{
                //    return new ActiveDeviceSessionData
                //    {
                //        UserId = reader.GetInt32(reader.GetOrdinal("UserId")),   
                //        DeviceId = reader.GetString(reader.GetOrdinal("DeviceId")),
                //        DeviceName = reader.GetString(reader.GetOrdinal("DeviceName")),
                //        IpAddress = reader.GetString(reader.GetOrdinal("IpAddress")),
                //        LastActiveAt = reader.GetDateTime(reader.GetOrdinal("LastActiveAt"))
                //    };
                //}

                while (await reader.ReadAsync())
                {
                    ActiveUserData.ActiveUserList.Add(new ActiveDeviceSessionData
                    {
                        UserId = reader.GetInt32(reader.GetOrdinal("UserId")),
                        DeviceId = reader.GetString(reader.GetOrdinal("DeviceId")),
                        DeviceName = reader.GetString(reader.GetOrdinal("DeviceName")),
                        IpAddress = reader.GetString(reader.GetOrdinal("IpAddress")),
                        LastActiveAt = reader.GetDateTime(reader.GetOrdinal("LastActiveAt"))
                    });
                }

                return ActiveUserData;
            }
            catch(Exception ex)
            {
                throw ex;
            }

            
        }
        public async Task<bool> CheckDeviceActiveOrNotByUserIdAsync(int UserId, string deviceId, string deviceName)
        {
            try
            {
                int useridvalue = Convert.ToInt32(UserId);

                bool rowvalue = false;
                using var conn = new SqlConnection(_connectionString);
                await conn.OpenAsync();

                const string query = "select * from RefreshTokens where IsRevoked = 0 and UserId = @UserId and ExpiresAt > @CurrentDateTime and DeviceId = @DeviceId";

                using var cmd = new SqlCommand(query, conn);
                cmd.Parameters.AddWithValue("@UserId", useridvalue);
                cmd.Parameters.AddWithValue("@DeviceId", deviceId);
                cmd.Parameters.AddWithValue("@CurrentDateTime", DateTime.UtcNow);


                using var reader = await cmd.ExecuteReaderAsync();

                if (await reader.ReadAsync())
                {
                    return true;
                }
                else
                {
                    return false;
                }
            }
            catch(Exception ex)
            {
                //throw ex;
                return false;
            }

            
        }

        public async Task<bool> Createorsaveotpintodb(int Userid,string otp)
        {
            using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();

            // During registration
            var hasher = new PasswordHasher();

            

            string hashedOtp = hasher.HashPassword(otp);

            const string query = @"
    DELETE FROM SetPasswordTokens
    WHERE UserId = @UserId
      AND ExpiresAt < GETUTCDATE();

    INSERT INTO SetPasswordTokens
        (UserId, TokenHash, ExpiresAt, CreatedAt)
    VALUES
        (@UserId, @TokenHash, @ExpiresAt, @CreatedAt);
";


            //const string query = "insert into SetPasswordTokens (UserId ,TokenHash,ExpiresAt,CreatedAt) values( @UserId,@TokenHash,@ExpiresAt,@CreatedAt)";

            using var cmd = new SqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@UserId", Userid);
            cmd.Parameters.AddWithValue("@TokenHash", hashedOtp);
            cmd.Parameters.AddWithValue("@ExpiresAt", DateTime.UtcNow.AddMinutes(10));
            cmd.Parameters.AddWithValue("@CreatedAt", DateTime.UtcNow);


            //using var reader = await cmd.ExecuteReaderAsync();
            int isDataCount = await cmd.ExecuteNonQueryAsync();

            if (isDataCount > 0)
            {
                conn.CloseAsync();
                return true;
            }
            else
            {
                conn.CloseAsync();
                return false;
            }
        }
        public async Task<bool> Verifyintodb(int Userid,string otp)
        {
            using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();

            //var college = new List<object>();

            // During registration
            var hasher = new PasswordHasher();



            string hashedOtp = hasher.HashPassword(otp);


            //const string query = "select top 1 * from SetPasswordTokens where UserId = 9 and ExpiresAt < GETDATE() order by SetPasswordTokenId desc";

            //using var cmd = new SqlCommand(query, conn);
            //cmd.Parameters.AddWithValue("@UserId", Userid);
            //cmd.Parameters.AddWithValue("@TokenHash", hashedOtp);
            //cmd.Parameters.AddWithValue("@ExpiresAt", DateTime.UtcNow.AddMinutes(10));
            //cmd.Parameters.AddWithValue("@CreatedAt", DateTime.UtcNow);


            ////using var reader = await cmd.ExecuteReaderAsync();
            //int isDataCount = await cmd.ExecuteNonQueryAsync();

            //if (isDataCount > 0)
            //{
            //    conn.CloseAsync();
            //    return true;
            //}
            //else
            //{
            //    conn.CloseAsync();
            //    return false;
            //}

            string query = "SELECT TOP 1 * from SetPasswordTokens WHERE UserId = @UserId  AND ExpiresAt > @CreatedAt  AND UsedAt IS NULL ORDER BY CreatedAt DESC;";

            using var cmd = new SqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@UserId", Userid);
            cmd.Parameters.AddWithValue("@CreatedAt", DateTime.UtcNow);


            using var reader = await cmd.ExecuteReaderAsync();

            string TokenHash = "";
            string ExpiresAt;



            if (await reader.ReadAsync())
            {

                TokenHash = Convert.ToString(reader["TokenHash"]);
                ExpiresAt = Convert.ToString(reader["ExpiresAt"]);

                //college.Add(new
                //{
                   
                //    ExpiresAt = reader["ExpiresAt"]
                //});
                
            }

            conn.CloseAsync();

            bool isCorrect = BCrypt.Net.BCrypt.Verify(otp, TokenHash);

            if (isCorrect)
            {
                return true;
            }
            else
            {
                return false;
            }


                

        }


        public async Task<bool> ResetUpdatepassword(int Userid, string newPassword)
        {
            using var conn = new SqlConnection(_connectionString);


            await conn.OpenAsync();

            var hasher = new PasswordHasher();

            string hashedNewPassword = hasher.HashPassword(newPassword);


            const string query = @"update users set PasswordHash = @hashedNewPassword where userid = @UserId";

            using var cmd = new SqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@UserId", Userid);
            cmd.Parameters.AddWithValue("@hashedNewPassword", hashedNewPassword);

            //using var reader = await cmd.ExecuteReaderAsync();
            int isDataCount = await cmd.ExecuteNonQueryAsync();

            if (isDataCount > 0)
            {
                conn.CloseAsync();
                return true;
            }
            else
            {
                conn.CloseAsync();
                return false;
            }


        }

    }
}
