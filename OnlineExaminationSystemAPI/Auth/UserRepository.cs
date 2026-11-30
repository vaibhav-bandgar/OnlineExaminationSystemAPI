using Microsoft.Data.SqlClient;
using OnlineExaminationSystem.Server.Interfaces;
using OnlineExaminationSystemAPI.Model.Auth.Dtos;
using OnlineExaminationSystemAPI.Model.Auth.user;

namespace OnlineExaminationSystemAPI.Auth
{
    public class UserRepository : IUserRepository
    {
        private readonly string _connectionString;

        public UserRepository(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("ApplicationString");
        }

        public async Task<UserDto?> GetByEmailAsync(string email)
        {
            using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();

            const string query = @"SELECT userid id, Email, PasswordHash, Role, CollegeId,( FirstName +' '+lastname)FullName, s.Status, u.MaxConcurrentDevices FROM Users u left join Status s on s.StatusId = u.Status WHERE Email = @email ";

            using var cmd = new SqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@Email", email);

            using var reader = await cmd.ExecuteReaderAsync();

            if (await reader.ReadAsync())
            {
                return MapUser(reader);
            }

            return null;
        }

        public async Task<UserDto?> GetByIdAsync(int id)
        {
            using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();

            const string query = @"SELECT UserId Id, Email, PasswordHash, Role, CollegeId, ( FirstName +' '+lastname) FullName, s.Status, u.MaxConcurrentDevices FROM Users u left join Status s on s.StatusId = u.Status WHERE UserId = @Id";

            using var cmd = new SqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@Id", id);

            using var reader = await cmd.ExecuteReaderAsync();

            if (await reader.ReadAsync())
            {
                return MapUser(reader);
            }

            return null;
        }

        private static UserDto MapUser(SqlDataReader reader)
        {
            try
            {
                return new UserDto
                {
                    Id = reader.GetInt32(reader.GetOrdinal("Id")),
                    Email = reader.GetString(reader.GetOrdinal("Email")),
                    //PasswordHash = reader.GetString(reader.GetOrdinal("PasswordHash")),
                    PasswordHash = reader.IsDBNull(reader.GetOrdinal("PasswordHash"))
            ? null
            : reader.GetString(reader.GetOrdinal("PasswordHash")),
                    Role = reader.GetString(reader.GetOrdinal("Role")),
                    CollegeId = reader.IsDBNull(reader.GetOrdinal("CollegeId"))
            ? 0
            : reader.GetInt32(reader.GetOrdinal("CollegeId")),
                    FullName = reader.GetString(reader.GetOrdinal("FullName")),
                    Status = reader.IsDBNull(reader.GetOrdinal("Status"))
            ? "Pending"
            : reader.GetString(reader.GetOrdinal("Status")),
                    MaxConcurrentDevices = reader.IsDBNull(reader.GetOrdinal("MaxConcurrentDevices"))
            ? 1
            : reader.GetInt32(reader.GetOrdinal("MaxConcurrentDevices"))
                };
            }
            catch(Exception ex)
            {
                return null;
            }
           
        }
    }
}
