using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using OnlineExaminationSystemAPI.Auth;
using OnlineExaminationSystemAPI.Services;
using System.Security.Claims;

namespace OnlineExaminationSystemAPI.Controllers
{
    [ApiController]
    public class ProfileController : ControllerBase
    {
        private readonly IConfiguration _configuration;
        private readonly IAuditLogService _audit;

        public ProfileController(IConfiguration configuration, IAuditLogService audit)
        {
            _configuration = configuration;
            _audit = audit;
        }

        private string ConnStr => _configuration["ConnectionStrings:ApplicationString"]!;

        private int GetUserId()
        {
            var raw = User.FindFirstValue(ClaimTypes.NameIdentifier)
                   ?? User.FindFirstValue(System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.Sub);
            return int.TryParse(raw, out var id) ? id : 0;
        }

        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        // GET /api/platform/branding  (public — used by Login, Register & Sidebars)
        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        [AllowAnonymous]
        [HttpGet("api/platform/branding")]
        public async Task<IActionResult> GetBranding()
        {
            try
            {
                await using var conn = new SqlConnection(ConnStr);
                await conn.OpenAsync();
                const string sql = "SELECT TOP 1 PlatformName, LogoUrl FROM dbo.PlatformSettings WHERE Id = 1";
                await using var cmd = new SqlCommand(sql, conn);
                await using var r = await cmd.ExecuteReaderAsync();
                if (await r.ReadAsync())
                {
                    var name = r["PlatformName"]?.ToString();
                    var logo = r["LogoUrl"] == DBNull.Value ? null : r["LogoUrl"]?.ToString();
                    return Ok(new
                    {
                        platformName = string.IsNullOrWhiteSpace(name) ? "Online Examination System" : name,
                        logoUrl = string.IsNullOrWhiteSpace(logo) ? null : logo
                    });
                }
            }
            catch
            {
                // Fallback safely if PlatformSettings table is missing
            }

            return Ok(new { platformName = "Online Examination System", logoUrl = (string?)null });
        }

        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        // GET /api/profile
        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        [Authorize]
        [HttpGet("api/profile")]
        public async Task<IActionResult> GetProfile()
        {
            var userId = GetUserId();
            if (userId == 0) return Unauthorized();

            await using var conn = new SqlConnection(ConnStr);
            await conn.OpenAsync();

            const string sql = @"
                SELECT u.UserId, u.Role, u.FirstName, u.LastName, u.Email, u.PhoneNumber, u.Dbo, u.Gender,
                       ISNULL(NULLIF(u.Department,''), ISNULL(tp.Department,'')) AS Department,
                       ISNULL(NULLIF(u.EmployeeCode,''), ISNULL(tp.EmployeeCode,'')) AS EmployeeCode,
                       ISNULL(NULLIF(u.RollNumber,''), ISNULL(sp.RollNumber,'')) AS RollNumber,
                       ISNULL(u.Course,'') AS Course,
                       ISNULL(u.Semester,'') AS Semester,
                       ISNULL(c.Name,'Platform') AS CollegeName
                FROM Users u
                LEFT JOIN Colleges c ON c.CollegeId = u.CollegeId
                LEFT JOIN TeacherProfiles tp ON tp.UserId = u.UserId
                LEFT JOIN StudentProfiles sp ON sp.UserId = u.UserId
                WHERE u.UserId = @uid";

            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@uid", userId);
            await using var r = await cmd.ExecuteReaderAsync();
            if (!await r.ReadAsync()) return NotFound(new { message = "User not found." });

            return Ok(new
            {
                userId = r.GetInt32(0),
                role = r["Role"].ToString()!,
                firstName = r["FirstName"]?.ToString() ?? "",
                lastName = r["LastName"]?.ToString() ?? "",
                email = r["Email"]?.ToString() ?? "",
                phoneNumber = r["PhoneNumber"] == DBNull.Value ? "" : r["PhoneNumber"].ToString()!,
                dob = r["Dbo"] == DBNull.Value ? "" : Convert.ToDateTime(r["Dbo"]).ToString("yyyy-MM-dd"),
                gender = r["Gender"]?.ToString() ?? "",
                department = r["Department"]?.ToString() ?? "",
                employeeCode = r["EmployeeCode"]?.ToString() ?? "",
                rollNumber = r["RollNumber"]?.ToString() ?? "",
                course = r["Course"]?.ToString() ?? "",
                semester = r["Semester"]?.ToString() ?? "",
                collegeName = r["CollegeName"]?.ToString() ?? "Platform"
            });
        }

        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        // PUT /api/profile
        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        [Authorize]
        [HttpPut("api/profile")]
        public async Task<IActionResult> UpdateProfile([FromBody] UpdateProfileRequest req)
        {
            var userId = GetUserId();
            if (userId == 0) return Unauthorized();
            if (string.IsNullOrWhiteSpace(req.FirstName) || string.IsNullOrWhiteSpace(req.LastName))
                return BadRequest(new { message = "First name and last name are required." });

            object phoneVal = DBNull.Value;
            if (!string.IsNullOrWhiteSpace(req.PhoneNumber))
            {
                var digits = new string(req.PhoneNumber.Where(char.IsDigit).ToArray());
                if (!long.TryParse(digits, out var ph))
                    return BadRequest(new { message = "Phone number must contain valid digits." });
                phoneVal = ph;
            }

            object dobVal = DBNull.Value;
            if (!string.IsNullOrWhiteSpace(req.Dob))
            {
                if (!DateTime.TryParse(req.Dob, out var parsedDob))
                    return BadRequest(new { message = "Invalid date of birth." });
                dobVal = parsedDob;
            }

            await using var conn = new SqlConnection(ConnStr);
            await conn.OpenAsync();

            string? role = null;
            await using (var rc = new SqlCommand("SELECT Role FROM Users WHERE UserId=@uid", conn))
            {
                rc.Parameters.AddWithValue("@uid", userId);
                role = (await rc.ExecuteScalarAsync())?.ToString();
            }
            if (role == null) return NotFound();

            const string sql = @"
                UPDATE Users
                SET FirstName = @fn,
                    LastName = @ln,
                    PhoneNumber = @ph,
                    Dbo = @dob,
                    Gender = @gender,
                    Department = @dept,
                    EmployeeCode = @emp,
                    RollNumber = @roll,
                    Course = @course,
                    Semester = @sem,
                    UpdatedAt = SYSUTCDATETIME()
                WHERE UserId = @uid";

            await using (var cmd = new SqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("@fn", req.FirstName.Trim());
                cmd.Parameters.AddWithValue("@ln", req.LastName.Trim());
                cmd.Parameters.AddWithValue("@ph", phoneVal);
                cmd.Parameters.AddWithValue("@dob", dobVal);
                cmd.Parameters.AddWithValue("@gender", string.IsNullOrWhiteSpace(req.Gender) ? DBNull.Value : req.Gender.Trim());
                cmd.Parameters.AddWithValue("@dept", string.IsNullOrWhiteSpace(req.Department) ? DBNull.Value : req.Department.Trim());
                cmd.Parameters.AddWithValue("@emp", string.IsNullOrWhiteSpace(req.EmployeeCode) ? DBNull.Value : req.EmployeeCode.Trim());
                cmd.Parameters.AddWithValue("@roll", string.IsNullOrWhiteSpace(req.RollNumber) ? DBNull.Value : req.RollNumber.Trim());
                cmd.Parameters.AddWithValue("@course", string.IsNullOrWhiteSpace(req.Course) ? DBNull.Value : req.Course.Trim());
                cmd.Parameters.AddWithValue("@sem", string.IsNullOrWhiteSpace(req.Semester) ? DBNull.Value : req.Semester.Trim());
                cmd.Parameters.AddWithValue("@uid", userId);
                await cmd.ExecuteNonQueryAsync();
            }

            if (role == "Teacher")
            {
                const string tpSql = @"
                    IF EXISTS (SELECT 1 FROM TeacherProfiles WHERE UserId=@uid)
                        UPDATE TeacherProfiles SET Department=@dept, EmployeeCode=@emp WHERE UserId=@uid
                    ELSE
                        INSERT INTO TeacherProfiles (UserId, Department, EmployeeCode) VALUES (@uid, @dept, @emp)";
                await using var tp = new SqlCommand(tpSql, conn);
                tp.Parameters.AddWithValue("@uid", userId);
                tp.Parameters.AddWithValue("@dept", (req.Department ?? "").Trim());
                tp.Parameters.AddWithValue("@emp", (req.EmployeeCode ?? "").Trim());
                await tp.ExecuteNonQueryAsync();
            }
            else if (role == "Student")
            {
                const string spSql = @"
                    IF EXISTS (SELECT 1 FROM StudentProfiles WHERE UserId=@uid)
                        UPDATE StudentProfiles SET RollNumber=@roll, Department=@dept WHERE UserId=@uid
                    ELSE
                        INSERT INTO StudentProfiles (UserId, RollNumber, Department, OnboardedVia) VALUES (@uid, @roll, @dept, 'Profile')";
                await using var sp = new SqlCommand(spSql, conn);
                sp.Parameters.AddWithValue("@uid", userId);
                sp.Parameters.AddWithValue("@roll", (req.RollNumber ?? "").Trim());
                sp.Parameters.AddWithValue("@dept", (req.Department ?? "").Trim());
                await sp.ExecuteNonQueryAsync();
            }

            await _audit.LogAsync("Profile Updated", $"{role} UserId={userId} updated own profile", "Info");
            return Ok(new { message = "Profile updated successfully." });
        }

        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        // POST /api/profile/change-password
        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        [Authorize]
        [HttpPost("api/profile/change-password")]
        public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest req)
        {
            var userId = GetUserId();
            if (userId == 0) return Unauthorized();
            if (string.IsNullOrWhiteSpace(req.NewPassword) || req.NewPassword.Trim().Length < 6)
                return BadRequest(new { message = "New password must be at least 6 characters." });

            await using var conn = new SqlConnection(ConnStr);
            await conn.OpenAsync();

            string? currentHash = null;
            await using (var cmd = new SqlCommand("SELECT PasswordHash FROM Users WHERE UserId=@uid", conn))
            {
                cmd.Parameters.AddWithValue("@uid", userId);
                var raw = await cmd.ExecuteScalarAsync();
                currentHash = raw == null || raw == DBNull.Value ? null : raw.ToString();
            }

            var hasher = new PasswordHasher();
            if (!string.IsNullOrEmpty(currentHash) &&
                (string.IsNullOrEmpty(req.CurrentPassword) || !hasher.VerifyPassword(req.CurrentPassword, currentHash)))
            {
                return BadRequest(new { message = "Current password is incorrect." });
            }

            var newHash = hasher.HashPassword(req.NewPassword.Trim());
            await using (var upd = new SqlCommand("UPDATE Users SET PasswordHash=@pw, UpdatedAt=SYSUTCDATETIME() WHERE UserId=@uid", conn))
            {
                upd.Parameters.AddWithValue("@pw", newHash);
                upd.Parameters.AddWithValue("@uid", userId);
                await upd.ExecuteNonQueryAsync();
            }

            await _audit.LogAsync("Password Changed", $"UserId={userId} changed own password", "Security");
            return Ok(new { message = "Password changed successfully." });
        }

        public record UpdateProfileRequest(
            string FirstName, string LastName, string? PhoneNumber, string? Dob, string? Gender,
            string? Department, string? EmployeeCode, string? RollNumber, string? Course, string? Semester);

        public record ChangePasswordRequest(string? CurrentPassword, string NewPassword);
    }
}
