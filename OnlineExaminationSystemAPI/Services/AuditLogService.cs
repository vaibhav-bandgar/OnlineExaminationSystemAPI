using Microsoft.Data.SqlClient;

namespace OnlineExaminationSystemAPI.Services
{
    public interface IAuditLogService
    {
        Task LogAsync(string pageName, string description, string type = "System");
    }

    public class AuditLogService : IAuditLogService
    {
        private readonly string _connectionString;

        public AuditLogService(IConfiguration configuration)
        {
            _connectionString = configuration["ConnectionStrings:ApplicationString"] ?? "";
        }

        public async Task LogAsync(string pageName, string description, string type = "System")
        {
            if (string.IsNullOrWhiteSpace(_connectionString)) return;

            try
            {
                using var conn = new SqlConnection(_connectionString);
                await conn.OpenAsync();
                string query = @"
                    INSERT INTO dbo.AuditLogs (PageName, Description, Type, CreatedAt, isDeleted)
                    VALUES (@PageName, @Description, @Type, GETDATE(), 0)";
                using var cmd = new SqlCommand(query, conn);
                cmd.Parameters.AddWithValue("@PageName", pageName ?? "System Event");
                cmd.Parameters.AddWithValue("@Description", description ?? "");
                cmd.Parameters.AddWithValue("@Type", type ?? "System");
                await cmd.ExecuteNonQueryAsync();
            }
            catch
            {
                // Never let audit logging failure break the primary request flow
            }
        }
    }
}
