using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using OnlineExaminationSystemAPI.Auth;
using OnlineExaminationSystemAPI.Services;
using System.Data;
using System.Security.Claims;

namespace OnlineExaminationSystemAPI.Controllers
{
    [ApiController]
    [Route("api/collegeadmin")]
    [Authorize]
    public class CollegeAdminController : ControllerBase
    {
        private readonly IConfiguration _configuration;
        private readonly IAuditLogService _audit;

        public CollegeAdminController(IConfiguration configuration, IAuditLogService audit)
        {
            _configuration = configuration;
            _audit = audit;
        }

        // ── helpers ─────────────────────────────────────────────────────────────
        private string ConnStr => _configuration["ConnectionStrings:ApplicationString"]!;

        private int GetCollegeId()
        {
            var raw = User.FindFirstValue("collegeId");
            return int.TryParse(raw, out var id) ? id : 0;
        }

        private int GetUserId()
        {
            var raw = User.FindFirstValue(ClaimTypes.NameIdentifier)
                   ?? User.FindFirstValue(System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.Sub);
            return int.TryParse(raw, out var id) ? id : 0;
        }

        private string GetUserRole() => User.FindFirstValue("Role") ?? "";

        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        // GET /api/collegeadmin/dashboard
        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        [HttpGet("dashboard")]
        public async Task<IActionResult> GetDashboard()
        {
            var collegeId = GetCollegeId();
            var userId = GetUserId();
            if (collegeId == 0) return Unauthorized(new { message = "Invalid college context." });

            await using var conn = new SqlConnection(ConnStr);
            await conn.OpenAsync();

            // ── KPI counts ───────────────────────────────────────────────────────
            int totalStudents = 0, totalTeachers = 0, activeExams = 0, pendingApprovals = 0;

            var kpiSql = @"
                SELECT
                    (SELECT COUNT(*) FROM Users WHERE CollegeId=@cid AND Role='Student') AS TotalStudents,
                    (SELECT COUNT(*) FROM Users WHERE CollegeId=@cid AND Role='Teacher') AS TotalTeachers,
                    (SELECT COUNT(*) FROM Users WHERE CollegeId=@cid AND Role IN ('Student','Teacher')
                        AND Status=1) AS PendingApprovals,
                    (SELECT COUNT(*) FROM Exams WHERE CollegeId=@cid AND Status='Published' AND IsDeleted=0) AS ActiveExams";

            await using (var cmd = new SqlCommand(kpiSql, conn))
            {
                cmd.Parameters.AddWithValue("@cid", collegeId);
                await using var r = await cmd.ExecuteReaderAsync();
                if (await r.ReadAsync())
                {
                    totalStudents = r.GetInt32(0);
                    totalTeachers = r.GetInt32(1);
                    pendingApprovals = r.GetInt32(2);
                    activeExams = r.GetInt32(3);
                }
            }

            // ── College & admin name ────────────────────────────────────────────
            string collegeName = "", adminName = "College Admin", adminInitials = "CA";
            var metaSql = @"
                SELECT c.Name, u.FirstName + ' ' + u.LastName AS FullName
                FROM Colleges c
                LEFT JOIN Users u ON u.UserId=@uid
                WHERE c.CollegeId=@cid AND ISNULL(c.isDeleted,0)=0";

            await using (var cmd = new SqlCommand(metaSql, conn))
            {
                cmd.Parameters.AddWithValue("@cid", collegeId);
                cmd.Parameters.AddWithValue("@uid", userId);
                await using var r = await cmd.ExecuteReaderAsync();
                if (await r.ReadAsync())
                {
                    collegeName = r["Name"]?.ToString() ?? "";
                    adminName = r["FullName"]?.ToString() ?? "College Admin";
                    if (adminName.Length >= 2)
                        adminInitials = string.Join("", adminName.Split(' ').Take(2).Select(w => w[0].ToString().ToUpper()));
                }
            }

            // ── Pending teacher/student approvals (top 5) ───────────────────────
            var approvals = new List<object>();
            var approvalSql = @"
                SELECT TOP 5 u.UserId, u.FirstName+' '+u.LastName AS FullName,
                    u.Email, u.Role, u.CreatedAt,
                    ISNULL(tp.Department,'General') AS Department
                FROM Users u
                LEFT JOIN TeacherProfiles tp ON tp.UserId=u.UserId
                WHERE u.CollegeId=@cid AND u.Role IN ('Teacher','Student')
                    AND u.Status=1
                ORDER BY u.CreatedAt DESC";

            await using (var cmd = new SqlCommand(approvalSql, conn))
            {
                cmd.Parameters.AddWithValue("@cid", collegeId);
                await using var r = await cmd.ExecuteReaderAsync();
                while (await r.ReadAsync())
                {
                    var created = r.GetDateTime(r.GetOrdinal("CreatedAt"));
                    approvals.Add(new
                    {
                        id = r["UserId"].ToString()!,
                        fullName = r["FullName"].ToString()!,
                        email = r["Email"].ToString()!,
                        department = r["Department"].ToString()!,
                        role = r["Role"].ToString()!,
                        requestedLabel = FormatRelative(created)
                    });
                }
            }

            // ── Recent activity from AuditLogs (top 8) ─────────────────────────
            var activity = new List<object>();
            var actSql = @"
                SELECT TOP 8 AuditMasterId, PageName, Description, Type, CreatedAt
                FROM AuditLogs
                WHERE ISNULL(isDeleted,0)=0
                ORDER BY CreatedAt DESC";

            await using (var cmd = new SqlCommand(actSql, conn))
            {
                await using var r = await cmd.ExecuteReaderAsync();
                int idx = 0;
                while (await r.ReadAsync())
                {
                    var t = r["Type"]?.ToString() ?? "Info";
                    var (icon, color) = t switch
                    {
                        "Critical" or "Error" => ("🔴", "red"),
                        "Warning" => ("🟡", "orange"),
                        "Success" => ("✅", "green"),
                        _ => ("📋", "blue")
                    };
                    activity.Add(new
                    {
                        id = r["AuditMasterId"].ToString()!,
                        icon,
                        iconColor = color,
                        text = r["Description"]?.ToString() ?? "",
                        boldText = r["PageName"]?.ToString() ?? "",
                        timeLabel = FormatRelative(Convert.ToDateTime(r["CreatedAt"]))
                    });
                    idx++;
                }
            }

            await _audit.LogAsync("CollegeAdmin Dashboard", "Dashboard viewed", "Info");

            return Ok(new
            {
                collegeName,
                adminName,
                adminInitials,
                stats = new[]
                {
                    new { icon="🎓", iconColor="blue",   value=totalStudents,    label="Total Students",        trendLabel=(string?)null, trendDirection=(string?)null },
                    new { icon="🧑‍🏫", iconColor="green",  value=totalTeachers,    label="Total Teachers",        trendLabel=(string?)null, trendDirection=(string?)null },
                    new { icon="📝", iconColor="orange", value=activeExams,       label="Active Exams",          trendLabel=(string?)null, trendDirection=(string?)null },
                    new { icon="⏳", iconColor="purple", value=pendingApprovals,  label="Pending Approvals",     trendLabel=(string?)null, trendDirection=(string?)null },
                },
                pendingApprovals = approvals,
                pendingApprovalCount = pendingApprovals,
                activity,
                upcomingExams = Array.Empty<object>(),
                quickActions = new[]
                {
                    new { id="add-teacher",    icon="🧑‍🏫", label="Add Teacher"    },
                    new { id="view-students",  icon="🎓",   label="View Students"  },
                    new { id="view-teachers",  icon="👥",   label="View Teachers"  },
                    new { id="audit-logs",     icon="🧾",   label="Audit Logs"     },
                }
            });
        }

        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        // GET /api/collegeadmin/teachers?page=1&pageSize=20&status=&search=
        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        [HttpGet("teachers")]
        public async Task<IActionResult> GetTeachers(
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20,
            [FromQuery] string? status = null,
            [FromQuery] string? search = null)
        {
            var collegeId = GetCollegeId();
            if (collegeId == 0) return Unauthorized();

            await using var conn = new SqlConnection(ConnStr);
            await conn.OpenAsync();

            var where = new List<string> { "u.CollegeId=@cid", "u.Role='Teacher'" };
            if (!string.IsNullOrWhiteSpace(status) && status != "All")
            {
                var statusId = status switch { "Active" => 2, "Pending" => 1, "Suspended" => 5, "Rejected" => 4, _ => 0 };
                if (statusId > 0) where.Add($"u.Status={statusId}");
            }
            if (!string.IsNullOrWhiteSpace(search))
                where.Add("(u.FirstName+' '+u.LastName LIKE @srch OR u.Email LIKE @srch OR tp.Department LIKE @srch OR u.Department LIKE @srch OR tp.EmployeeCode LIKE @srch OR u.EmployeeCode LIKE @srch)");

            var whereClause = "WHERE " + string.Join(" AND ", where);
            var offset = (page - 1) * pageSize;

            var countSql = $@"
                SELECT COUNT(*) FROM Users u
                LEFT JOIN TeacherProfiles tp ON tp.UserId=u.UserId
                {whereClause}";

            var dataSql = $@"
                SELECT u.UserId, u.FirstName, u.LastName, u.Email, u.CreatedAt,
                    s.Status, u.Status AS StatusId,
                    ISNULL(NULLIF(tp.Department,''), ISNULL(u.Department,'')) AS Department,
                    ISNULL(NULLIF(tp.EmployeeCode,''), ISNULL(u.EmployeeCode,'')) AS EmployeeCode,
                    ISNULL(u.PhoneNumber,'') AS Phone
                FROM Users u
                LEFT JOIN TeacherProfiles tp ON tp.UserId=u.UserId
                LEFT JOIN Status s ON s.StatusId=u.Status
                {whereClause}
                ORDER BY u.CreatedAt DESC
                OFFSET {offset} ROWS FETCH NEXT {pageSize} ROWS ONLY";

            int total = 0;
            await using (var cmd = new SqlCommand(countSql, conn))
            {
                cmd.Parameters.AddWithValue("@cid", collegeId);
                if (!string.IsNullOrWhiteSpace(search)) cmd.Parameters.AddWithValue("@srch", $"%{search}%");
                total = (int)await cmd.ExecuteScalarAsync()!;
            }

            var teachers = new List<object>();
            await using (var cmd = new SqlCommand(dataSql, conn))
            {
                cmd.Parameters.AddWithValue("@cid", collegeId);
                if (!string.IsNullOrWhiteSpace(search)) cmd.Parameters.AddWithValue("@srch", $"%{search}%");
                await using var r = await cmd.ExecuteReaderAsync();
                while (await r.ReadAsync())
                {
                    teachers.Add(new
                    {
                        userId = r.GetInt32(0),
                        firstName = r["FirstName"]?.ToString() ?? "",
                        lastName = r["LastName"]?.ToString() ?? "",
                        email = r["Email"]?.ToString() ?? "",
                        createdAt = r.GetDateTime(r.GetOrdinal("CreatedAt")),
                        status = r["Status"]?.ToString() ?? "Unknown",
                        statusId = r.GetInt32(r.GetOrdinal("StatusId")),
                        department = r["Department"]?.ToString() ?? "",
                        employeeCode = r["EmployeeCode"]?.ToString() ?? "",
                        phone = r["Phone"]?.ToString() ?? "",
                    });
                }
            }

            return Ok(new { total, page, pageSize, teachers });
        }

        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        // GET /api/collegeadmin/students?page=1&pageSize=20&status=&search=
        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        [HttpGet("students")]
        public async Task<IActionResult> GetStudents(
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20,
            [FromQuery] string? status = null,
            [FromQuery] string? search = null)
        {
            var collegeId = GetCollegeId();
            if (collegeId == 0) return Unauthorized();

            await using var conn = new SqlConnection(ConnStr);
            await conn.OpenAsync();

            var where = new List<string> { "u.CollegeId=@cid", "u.Role='Student'" };
            if (!string.IsNullOrWhiteSpace(status) && status != "All")
            {
                var statusId = status switch { "Active" => 2, "Pending" => 1, "Suspended" => 5, "Rejected" => 4, _ => 0 };
                if (statusId > 0) where.Add($"u.Status={statusId}");
            }
            if (!string.IsNullOrWhiteSpace(search))
                where.Add("(u.FirstName+' '+u.LastName LIKE @srch OR u.Email LIKE @srch OR sp.RollNumber LIKE @srch OR u.RollNumber LIKE @srch OR u.Course LIKE @srch)");

            var whereClause = "WHERE " + string.Join(" AND ", where);
            var offset = (page - 1) * pageSize;

            var countSql = $@"
                SELECT COUNT(*) FROM Users u
                LEFT JOIN StudentProfiles sp ON sp.UserId=u.UserId
                {whereClause}";

            var dataSql = $@"
                SELECT u.UserId, u.FirstName, u.LastName, u.Email, u.CreatedAt,
                    s.Status, u.Status AS StatusId,
                    ISNULL(NULLIF(sp.RollNumber,''), ISNULL(u.RollNumber,'')) AS RollNumber,
                    ISNULL(u.Course,'') AS Course,
                    ISNULL(u.Semester,'') AS Semester,
                    ISNULL(u.PhoneNumber,'') AS Phone
                FROM Users u
                LEFT JOIN StudentProfiles sp ON sp.UserId=u.UserId
                LEFT JOIN Status s ON s.StatusId=u.Status
                {whereClause}
                ORDER BY u.CreatedAt DESC
                OFFSET {offset} ROWS FETCH NEXT {pageSize} ROWS ONLY";

            int total = 0;
            await using (var cmd = new SqlCommand(countSql, conn))
            {
                cmd.Parameters.AddWithValue("@cid", collegeId);
                if (!string.IsNullOrWhiteSpace(search)) cmd.Parameters.AddWithValue("@srch", $"%{search}%");
                total = (int)await cmd.ExecuteScalarAsync()!;
            }

            var students = new List<object>();
            await using (var cmd = new SqlCommand(dataSql, conn))
            {
                cmd.Parameters.AddWithValue("@cid", collegeId);
                if (!string.IsNullOrWhiteSpace(search)) cmd.Parameters.AddWithValue("@srch", $"%{search}%");
                await using var r = await cmd.ExecuteReaderAsync();
                while (await r.ReadAsync())
                {
                    students.Add(new
                    {
                        userId = r.GetInt32(0),
                        firstName = r["FirstName"]?.ToString() ?? "",
                        lastName = r["LastName"]?.ToString() ?? "",
                        email = r["Email"]?.ToString() ?? "",
                        createdAt = r.GetDateTime(r.GetOrdinal("CreatedAt")),
                        status = r["Status"]?.ToString() ?? "Unknown",
                        statusId = r.GetInt32(r.GetOrdinal("StatusId")),
                        rollNumber = r["RollNumber"]?.ToString() ?? "",
                        course = r["Course"]?.ToString() ?? "",
                        semester = r["Semester"]?.ToString() ?? "",
                        phone = r["Phone"]?.ToString() ?? "",
                    });
                }
            }

            return Ok(new { total, page, pageSize, students });
        }

        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        // POST /api/collegeadmin/users/{userId}/status
        // body: { "status": "Active"|"Suspended"|"Rejected" }
        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        [HttpPost("users/{userId}/status")]
        public async Task<IActionResult> SetUserStatus(int userId, [FromBody] SetStatusRequest req)
        {
            var collegeId = GetCollegeId();
            if (collegeId == 0) return Unauthorized();

            var statusId = req.Status switch
            {
                "Active" => 2,
                "Suspended" => 5,
                "Rejected" => 4,
                "Pending" => 1,
                _ => -1
            };
            if (statusId < 0) return BadRequest(new { message = "Invalid status." });

            await using var conn = new SqlConnection(ConnStr);
            await conn.OpenAsync();

            // Ensure the user belongs to this college
            var checkSql = "SELECT Role FROM Users WHERE UserId=@uid AND CollegeId=@cid";
            string? role = null;
            await using (var cmd = new SqlCommand(checkSql, conn))
            {
                cmd.Parameters.AddWithValue("@uid", userId);
                cmd.Parameters.AddWithValue("@cid", collegeId);
                role = (await cmd.ExecuteScalarAsync())?.ToString();
            }
            if (role == null) return NotFound(new { message = "User not found in this college." });

            var updateSql = "UPDATE Users SET Status=@sid WHERE UserId=@uid AND CollegeId=@cid";
            await using (var cmd = new SqlCommand(updateSql, conn))
            {
                cmd.Parameters.AddWithValue("@sid", statusId);
                cmd.Parameters.AddWithValue("@uid", userId);
                cmd.Parameters.AddWithValue("@cid", collegeId);
                await cmd.ExecuteNonQueryAsync();
            }

            await _audit.LogAsync("CollegeAdmin Users",
                $"{role} UserId={userId} status changed to {req.Status}", "Success");

            return Ok(new { message = $"Status updated to {req.Status}." });
        }

        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        // POST /api/collegeadmin/teachers
        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        [HttpPost("teachers")]
        public async Task<IActionResult> CreateTeacher([FromBody] CreateTeacherRequest req)
        {
            var collegeId = GetCollegeId();
            if (collegeId == 0) return Unauthorized();
            if (string.IsNullOrWhiteSpace(req.FirstName) || string.IsNullOrWhiteSpace(req.LastName) || string.IsNullOrWhiteSpace(req.Email))
                return BadRequest(new { message = "First name, last name, and email are required." });

            await using var conn = new SqlConnection(ConnStr);
            await conn.OpenAsync();

            await using (var dup = new SqlCommand("SELECT COUNT(*) FROM Users WHERE Email=@email", conn))
            {
                dup.Parameters.AddWithValue("@email", req.Email.Trim());
                if ((int)(await dup.ExecuteScalarAsync())! > 0)
                    return Conflict(new { message = "An account with this email already exists." });
            }

            var rawPassword = string.IsNullOrWhiteSpace(req.Password) ? "Teacher@123" : req.Password.Trim();
            var hashed = new PasswordHasher().HashPassword(rawPassword);

            int newUserId;
            await using var tx = await conn.BeginTransactionAsync();
            try
            {
                const string userSql = @"
                    INSERT INTO Users (CollegeId, Role, FirstName, LastName, Email, PasswordHash, Department, EmployeeCode, PhoneNumber, Status, CreatedAt)
                    OUTPUT INSERTED.UserId
                    VALUES (@cid, 'Teacher', @fn, @ln, @email, @pw, @dept, @emp, @phone, 2, GETUTCDATE())";

                await using (var cmd = new SqlCommand(userSql, conn, (SqlTransaction)tx))
                {
                    cmd.Parameters.AddWithValue("@cid", collegeId);
                    cmd.Parameters.AddWithValue("@fn", req.FirstName.Trim());
                    cmd.Parameters.AddWithValue("@ln", req.LastName.Trim());
                    cmd.Parameters.AddWithValue("@email", req.Email.Trim());
                    cmd.Parameters.AddWithValue("@pw", hashed);
                    cmd.Parameters.AddWithValue("@dept", (req.Department ?? "").Trim());
                    cmd.Parameters.AddWithValue("@emp", (req.EmployeeCode ?? "").Trim());
                    cmd.Parameters.AddWithValue("@phone", (req.Phone ?? "").Trim());
                    newUserId = (int)(await cmd.ExecuteScalarAsync())!;
                }

                const string profSql = @"
                    INSERT INTO TeacherProfiles (UserId, Department, EmployeeCode)
                    VALUES (@uid, @dept, @emp)";

                await using (var cmd = new SqlCommand(profSql, conn, (SqlTransaction)tx))
                {
                    cmd.Parameters.AddWithValue("@uid", newUserId);
                    cmd.Parameters.AddWithValue("@dept", (req.Department ?? "").Trim());
                    cmd.Parameters.AddWithValue("@emp", (req.EmployeeCode ?? "").Trim());
                    await cmd.ExecuteNonQueryAsync();
                }

                await tx.CommitAsync();
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }

            await _audit.LogAsync("CollegeAdmin Teachers",
                $"Created teacher {req.FirstName.Trim()} {req.LastName.Trim()} ({req.Email.Trim()}) CollegeId={collegeId}", "Success");

            return Ok(new { userId = newUserId, message = "Teacher created successfully." });
        }

        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        // POST /api/collegeadmin/students
        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        [HttpPost("students")]
        public async Task<IActionResult> CreateStudent([FromBody] CreateStudentRequest req)
        {
            var collegeId = GetCollegeId();
            if (collegeId == 0) return Unauthorized();
            if (string.IsNullOrWhiteSpace(req.FirstName) || string.IsNullOrWhiteSpace(req.LastName) || string.IsNullOrWhiteSpace(req.Email))
                return BadRequest(new { message = "First name, last name, and email are required." });

            await using var conn = new SqlConnection(ConnStr);
            await conn.OpenAsync();

            await using (var dup = new SqlCommand("SELECT COUNT(*) FROM Users WHERE Email=@email", conn))
            {
                dup.Parameters.AddWithValue("@email", req.Email.Trim());
                if ((int)(await dup.ExecuteScalarAsync())! > 0)
                    return Conflict(new { message = "An account with this email already exists." });
            }

            var rawPassword = string.IsNullOrWhiteSpace(req.Password) ? "Student@123" : req.Password.Trim();
            var hashed = new PasswordHasher().HashPassword(rawPassword);

            int newUserId;
            await using var tx = await conn.BeginTransactionAsync();
            try
            {
                newUserId = await InsertStudentRow(conn, (SqlTransaction)tx, collegeId, req, hashed);
                await tx.CommitAsync();
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }

            await _audit.LogAsync("CollegeAdmin Students",
                $"Created student {req.FirstName.Trim()} {req.LastName.Trim()} ({req.Email.Trim()}) CollegeId={collegeId}", "Success");

            return Ok(new { userId = newUserId, message = "Student created successfully." });
        }

        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        // POST /api/collegeadmin/students/bulk
        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        [HttpPost("students/bulk")]
        public async Task<IActionResult> BulkCreateStudents([FromBody] BulkCreateStudentsRequest req)
        {
            var collegeId = GetCollegeId();
            if (collegeId == 0) return Unauthorized();
            if (req.Students == null || req.Students.Count == 0)
                return BadRequest(new { message = "No student rows provided." });

            await using var conn = new SqlConnection(ConnStr);
            await conn.OpenAsync();

            var hasher = new PasswordHasher();
            var defaultHash = hasher.HashPassword("Student@123");

            int createdCount = 0;
            int skippedCount = 0;
            var errors = new List<string>();

            for (int i = 0; i < req.Students.Count; i++)
            {
                var row = req.Students[i];
                var rowNum = i + 1;
                if (string.IsNullOrWhiteSpace(row.FirstName) || string.IsNullOrWhiteSpace(row.LastName) || string.IsNullOrWhiteSpace(row.Email))
                {
                    skippedCount++;
                    errors.Add($"Row {rowNum}: missing first name, last name, or email.");
                    continue;
                }

                var email = row.Email.Trim();
                await using (var dup = new SqlCommand("SELECT COUNT(*) FROM Users WHERE Email=@email", conn))
                {
                    dup.Parameters.AddWithValue("@email", email);
                    if ((int)(await dup.ExecuteScalarAsync())! > 0)
                    {
                        skippedCount++;
                        errors.Add($"Row {rowNum} ({email}): email already exists.");
                        continue;
                    }
                }

                var pwHash = string.IsNullOrWhiteSpace(row.Password) ? defaultHash : hasher.HashPassword(row.Password.Trim());
                await using var tx = await conn.BeginTransactionAsync();
                try
                {
                    await InsertStudentRow(conn, (SqlTransaction)tx, collegeId, row, pwHash);
                    await tx.CommitAsync();
                    createdCount++;
                }
                catch (Exception ex)
                {
                    await tx.RollbackAsync();
                    skippedCount++;
                    errors.Add($"Row {rowNum} ({email}): {ex.Message}");
                }
            }

            await _audit.LogAsync("CollegeAdmin Students",
                $"Bulk student upload: {createdCount} created, {skippedCount} skipped. CollegeId={collegeId}", "Success");

            return Ok(new { createdCount, skippedCount, errors });
        }

        private static async Task<int> InsertStudentRow(
            SqlConnection conn, SqlTransaction tx, int collegeId, CreateStudentRequest req, string hashedPassword)
        {
            const string userSql = @"
                INSERT INTO Users (CollegeId, Role, FirstName, LastName, Email, PasswordHash, RollNumber, Course, Semester, PhoneNumber, Status, CreatedAt)
                OUTPUT INSERTED.UserId
                VALUES (@cid, 'Student', @fn, @ln, @email, @pw, @roll, @course, @sem, @phone, 2, GETUTCDATE())";

            int newUserId;
            await using (var cmd = new SqlCommand(userSql, conn, tx))
            {
                cmd.Parameters.AddWithValue("@cid", collegeId);
                cmd.Parameters.AddWithValue("@fn", req.FirstName.Trim());
                cmd.Parameters.AddWithValue("@ln", req.LastName.Trim());
                cmd.Parameters.AddWithValue("@email", req.Email.Trim());
                cmd.Parameters.AddWithValue("@pw", hashedPassword);
                cmd.Parameters.AddWithValue("@roll", (req.RollNumber ?? "").Trim());
                cmd.Parameters.AddWithValue("@course", (req.Course ?? "").Trim());
                cmd.Parameters.AddWithValue("@sem", (req.Semester ?? "").Trim());
                cmd.Parameters.AddWithValue("@phone", (req.Phone ?? "").Trim());
                newUserId = (int)(await cmd.ExecuteScalarAsync())!;
            }

            const string profSql = @"
                INSERT INTO StudentProfiles (UserId, RollNumber, OnboardedVia)
                VALUES (@uid, @roll, 'CollegeAdmin')";

            await using (var cmd = new SqlCommand(profSql, conn, tx))
            {
                cmd.Parameters.AddWithValue("@uid", newUserId);
                cmd.Parameters.AddWithValue("@roll", (req.RollNumber ?? "").Trim());
                await cmd.ExecuteNonQueryAsync();
            }

            return newUserId;
        }

        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        // GET /api/collegeadmin/audit-logs?page=1&pageSize=25&severity=&search=
        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        [HttpGet("audit-logs")]
        public async Task<IActionResult> GetAuditLogs(
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 25,
            [FromQuery] string? severity = null,
            [FromQuery] string? search = null)
        {
            var collegeId = GetCollegeId();
            if (collegeId == 0) return Unauthorized();

            await using var conn = new SqlConnection(ConnStr);
            await conn.OpenAsync();

            var where = new List<string>
            {
                "ISNULL(isDeleted,0)=0",
                "(PageName LIKE 'CollegeAdmin%' OR Description LIKE @cidTag)"
            };
            if (!string.IsNullOrWhiteSpace(severity) && severity != "All")
                where.Add("Type = @sev");
            if (!string.IsNullOrWhiteSpace(search))
                where.Add("(PageName LIKE @srch OR Description LIKE @srch)");

            var whereClause = "WHERE " + string.Join(" AND ", where);
            var offset = (page - 1) * pageSize;
            var cidTag = $"%CollegeId={collegeId}%";

            int total = 0, eventsToday = 0, warnings = 0, critical = 0;
            const string statsSql = @"
                SELECT
                    COUNT(*) AS Total,
                    SUM(CASE WHEN CAST(CreatedAt AS DATE) = CAST(GETUTCDATE() AS DATE) THEN 1 ELSE 0 END) AS EventsToday,
                    SUM(CASE WHEN Type = 'Warning' THEN 1 ELSE 0 END) AS Warnings,
                    SUM(CASE WHEN Type IN ('Critical','Error') THEN 1 ELSE 0 END) AS Critical
                FROM AuditLogs
                WHERE ISNULL(isDeleted,0)=0 AND (PageName LIKE 'CollegeAdmin%' OR Description LIKE @cidTag)";

            await using (var cmd = new SqlCommand(statsSql, conn))
            {
                cmd.Parameters.AddWithValue("@cidTag", cidTag);
                await using var r = await cmd.ExecuteReaderAsync();
                if (await r.ReadAsync())
                {
                    total = r.IsDBNull(0) ? 0 : r.GetInt32(0);
                    eventsToday = r.IsDBNull(1) ? 0 : r.GetInt32(1);
                    warnings = r.IsDBNull(2) ? 0 : r.GetInt32(2);
                    critical = r.IsDBNull(3) ? 0 : r.GetInt32(3);
                }
            }

            int filteredTotal = 0;
            await using (var cmd = new SqlCommand($"SELECT COUNT(*) FROM AuditLogs {whereClause}", conn))
            {
                cmd.Parameters.AddWithValue("@cidTag", cidTag);
                if (!string.IsNullOrWhiteSpace(severity) && severity != "All") cmd.Parameters.AddWithValue("@sev", severity);
                if (!string.IsNullOrWhiteSpace(search)) cmd.Parameters.AddWithValue("@srch", $"%{search}%");
                filteredTotal = (int)(await cmd.ExecuteScalarAsync())!;
            }

            var logs = new List<object>();
            var dataSql = $@"
                SELECT AuditMasterId, PageName, Description, Type, CreatedAt
                FROM AuditLogs
                {whereClause}
                ORDER BY CreatedAt DESC
                OFFSET {offset} ROWS FETCH NEXT {pageSize} ROWS ONLY";

            await using (var cmd = new SqlCommand(dataSql, conn))
            {
                cmd.Parameters.AddWithValue("@cidTag", cidTag);
                if (!string.IsNullOrWhiteSpace(severity) && severity != "All") cmd.Parameters.AddWithValue("@sev", severity);
                if (!string.IsNullOrWhiteSpace(search)) cmd.Parameters.AddWithValue("@srch", $"%{search}%");
                await using var r = await cmd.ExecuteReaderAsync();
                while (await r.ReadAsync())
                {
                    var created = r.GetDateTime(r.GetOrdinal("CreatedAt"));
                    logs.Add(new
                    {
                        id = r["AuditMasterId"].ToString()!,
                        pageName = r["PageName"]?.ToString() ?? "",
                        description = r["Description"]?.ToString() ?? "",
                        type = r["Type"]?.ToString() ?? "Info",
                        createdAt = created,
                        timeLabel = FormatRelative(created)
                    });
                }
            }

            return Ok(new
            {
                total = filteredTotal,
                page,
                pageSize,
                stats = new { totalEvents = total, eventsToday, warnings, critical },
                logs
            });
        }

        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        // GET /api/collegeadmin/settings
        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        [HttpGet("settings")]
        public async Task<IActionResult> GetSettings()
        {
            var collegeId = GetCollegeId();
            if (collegeId == 0) return Unauthorized();

            await using var conn = new SqlConnection(ConnStr);
            await conn.OpenAsync();

            const string sql = @"
                SELECT c.CollegeId, c.Name, c.Code, c.ContactEmail, c.Status, c.IsActive, c.CreatedAt,
                       ISNULL(cd.[Plan], 'Basic') AS [Plan], ISNULL(cd.TrialPeriod, 0) AS TrialPeriod
                FROM Colleges c
                LEFT JOIN CollegesDetails cd ON cd.CollegeId = c.CollegeId
                WHERE c.CollegeId = @cid AND ISNULL(c.isDeleted,0)=0";

            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@cid", collegeId);
            await using var r = await cmd.ExecuteReaderAsync();
            if (!await r.ReadAsync()) return NotFound(new { message = "College not found." });

            return Ok(new
            {
                collegeId = r.GetInt32(0),
                name = r["Name"]?.ToString() ?? "",
                code = r["Code"]?.ToString() ?? "",
                contactEmail = r["ContactEmail"]?.ToString() ?? "",
                status = r["Status"]?.ToString() ?? "",
                isActive = r["IsActive"] != DBNull.Value && Convert.ToBoolean(r["IsActive"]),
                createdAt = r["CreatedAt"] != DBNull.Value ? Convert.ToDateTime(r["CreatedAt"]) : DateTime.UtcNow,
                plan = r["Plan"]?.ToString() ?? "Basic",
                trialPeriod = r["TrialPeriod"] != DBNull.Value ? Convert.ToInt32(r["TrialPeriod"]) : 0
            });
        }

        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        // POST /api/collegeadmin/settings
        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        [HttpPost("settings")]
        public async Task<IActionResult> UpdateSettings([FromBody] UpdateCollegeSettingsRequest req)
        {
            var collegeId = GetCollegeId();
            if (collegeId == 0) return Unauthorized();
            if (string.IsNullOrWhiteSpace(req.Name) || string.IsNullOrWhiteSpace(req.ContactEmail))
                return BadRequest(new { message = "College name and contact email are required." });

            await using var conn = new SqlConnection(ConnStr);
            await conn.OpenAsync();

            const string sql = @"
                UPDATE Colleges
                SET Name = @name, ContactEmail = @email
                WHERE CollegeId = @cid AND ISNULL(isDeleted,0)=0";

            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@name", req.Name.Trim());
            cmd.Parameters.AddWithValue("@email", req.ContactEmail.Trim());
            cmd.Parameters.AddWithValue("@cid", collegeId);
            var rows = await cmd.ExecuteNonQueryAsync();
            if (rows == 0) return NotFound(new { message = "College not found." });

            await _audit.LogAsync("CollegeAdmin Settings",
                $"Updated college profile (Name={req.Name.Trim()}) CollegeId={collegeId}", "Success");

            return Ok(new { message = "College settings updated." });
        }

        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        // GET /api/collegeadmin/exams?status=&search=
        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        [HttpGet("exams")]
        public async Task<IActionResult> GetCollegeExams(
            [FromQuery] string? status = null,
            [FromQuery] string? search = null)
        {
            var collegeId = GetCollegeId();
            if (collegeId == 0) return Unauthorized();

            await using var conn = new SqlConnection(ConnStr);
            await conn.OpenAsync();

            var where = new List<string> { "e.CollegeId=@cid", "e.IsDeleted=0" };
            if (!string.IsNullOrWhiteSpace(status) && status != "All")
                where.Add("e.Status=@status");
            if (!string.IsNullOrWhiteSpace(search))
                where.Add("(e.Title LIKE @srch OR e.Subject LIKE @srch OR e.Course LIKE @srch OR u.FirstName+' '+u.LastName LIKE @srch)");

            var sql = $@"
                SELECT e.ExamId, e.Title, e.Subject, ISNULL(e.Course,'') AS Course, ISNULL(e.Semester,'') AS Semester,
                       e.DurationMinutes, e.TotalMarks, e.PassingMarks, e.Status, e.AllowTabSwitchLimit, e.CreatedAt,
                       ISNULL(u.FirstName + ' ' + u.LastName, 'Teacher') AS CreatedBy,
                       (SELECT COUNT(*) FROM ExamQuestions eq WHERE eq.ExamId=e.ExamId) AS QuestionCount,
                       (SELECT COUNT(*) FROM ExamAttempts ea WHERE ea.ExamId=e.ExamId AND ea.Status IN ('Submitted','AutoSubmitted')) AS AttemptCount
                FROM Exams e
                LEFT JOIN Users u ON u.UserId = e.CreatedByUserId
                WHERE {string.Join(" AND ", where)}
                ORDER BY e.CreatedAt DESC";

            var exams = new List<object>();
            int publishedCount = 0, draftCount = 0, closedCount = 0, totalSubmissions = 0;

            await using (var cmd = new SqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("@cid", collegeId);
                if (!string.IsNullOrWhiteSpace(status) && status != "All") cmd.Parameters.AddWithValue("@status", status);
                if (!string.IsNullOrWhiteSpace(search)) cmd.Parameters.AddWithValue("@srch", $"%{search}%");

                await using var r = await cmd.ExecuteReaderAsync();
                while (await r.ReadAsync())
                {
                    var st = r["Status"].ToString()!;
                    var attempts = r.GetInt32(r.GetOrdinal("AttemptCount"));
                    if (st == "Published") publishedCount++;
                    else if (st == "Closed") closedCount++;
                    else draftCount++;
                    totalSubmissions += attempts;

                    exams.Add(new
                    {
                        examId = r.GetInt32(0),
                        title = r["Title"].ToString()!,
                        subject = r["Subject"].ToString()!,
                        course = r["Course"].ToString()!,
                        semester = r["Semester"].ToString()!,
                        durationMinutes = r.GetInt32(r.GetOrdinal("DurationMinutes")),
                        totalMarks = r.GetInt32(r.GetOrdinal("TotalMarks")),
                        passingMarks = r.GetInt32(r.GetOrdinal("PassingMarks")),
                        status = st,
                        allowTabSwitchLimit = r.GetInt32(r.GetOrdinal("AllowTabSwitchLimit")),
                        createdBy = r["CreatedBy"].ToString()!,
                        questionCount = r.GetInt32(r.GetOrdinal("QuestionCount")),
                        attemptCount = attempts,
                        createdAt = r.GetDateTime(r.GetOrdinal("CreatedAt"))
                    });
                }
            }

            return Ok(new
            {
                stats = new
                {
                    totalExams = exams.Count,
                    publishedExams = publishedCount,
                    draftExams = draftCount,
                    closedExams = closedCount,
                    totalSubmissions
                },
                exams
            });
        }

        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        // POST /api/collegeadmin/exams/{examId}/status
        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        [HttpPost("exams/{examId}/status")]
        public async Task<IActionResult> SetCollegeExamStatus(int examId, [FromBody] SetStatusRequest req)
        {
            var collegeId = GetCollegeId();
            if (collegeId == 0) return Unauthorized();
            if (req.Status is not ("Draft" or "Published" or "Closed"))
                return BadRequest(new { message = "Invalid exam status." });

            await using var conn = new SqlConnection(ConnStr);
            await conn.OpenAsync();

            await using var cmd = new SqlCommand("UPDATE Exams SET Status=@s WHERE ExamId=@eid AND CollegeId=@cid AND IsDeleted=0", conn);
            cmd.Parameters.AddWithValue("@s", req.Status);
            cmd.Parameters.AddWithValue("@eid", examId);
            cmd.Parameters.AddWithValue("@cid", collegeId);
            if (await cmd.ExecuteNonQueryAsync() == 0)
                return NotFound(new { message = "Exam not found in this college." });

            await _audit.LogAsync("CollegeAdmin Exams", $"ExamId={examId} status set to {req.Status} CollegeId={collegeId}", "Success");
            return Ok(new { message = $"Exam status updated to {req.Status}." });
        }

        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        // GET /api/collegeadmin/results?examId=&search=
        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        [HttpGet("results")]
        public async Task<IActionResult> GetCollegeResults(
            [FromQuery] int? examId = null,
            [FromQuery] string? search = null)
        {
            var collegeId = GetCollegeId();
            if (collegeId == 0) return Unauthorized();

            await using var conn = new SqlConnection(ConnStr);
            await conn.OpenAsync();

            var examList = new List<object>();
            await using (var eCmd = new SqlCommand("SELECT ExamId, Title FROM Exams WHERE CollegeId=@cid AND IsDeleted=0 ORDER BY CreatedAt DESC", conn))
            {
                eCmd.Parameters.AddWithValue("@cid", collegeId);
                await using var er = await eCmd.ExecuteReaderAsync();
                while (await er.ReadAsync())
                    examList.Add(new { examId = er.GetInt32(0), title = er.GetString(1) });
            }

            var (results, passCount, avgPct, flaggedCount) = await QueryCollegeResults(conn, collegeId, examId, search);

            return Ok(new
            {
                stats = new
                {
                    totalAttempts = results.Count,
                    passCount,
                    avgPct,
                    flaggedCount
                },
                exams = examList,
                results
            });
        }

        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        // GET /api/collegeadmin/results/export?examId=&search=&format=excel|pdf|csv
        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        [HttpGet("results/export")]
        public async Task<IActionResult> ExportCollegeResults(
            [FromQuery] int? examId = null,
            [FromQuery] string? search = null,
            [FromQuery] string format = "excel")
        {
            var collegeId = GetCollegeId();
            if (collegeId == 0) return Unauthorized();

            await using var conn = new SqlConnection(ConnStr);
            await conn.OpenAsync();

            var (results, _, _, _) = await QueryCollegeResults(conn, collegeId, examId, search);
            var cols = new[] { "Student", "Roll No", "Email", "Exam", "Subject", "Score", "Total Marks", "Result", "Tab Switches", "Status", "Submitted" };
            var rows = results.Select(r => new[]
            {
                r.StudentName, r.RollNumber, r.Email, r.ExamTitle, r.Subject,
                r.Score.ToString(), r.TotalMarks.ToString(), r.Passed ? "Passed" : "Failed",
                r.TabSwitchCount.ToString(), r.Status, r.SubmittedAt?.ToString("yyyy-MM-dd HH:mm") ?? ""
            }).ToList();

            var file = ReportExportHelper.BuildExport("College Exam Results", "Results", "college-results", cols, rows, format);
            return File(file.Content, file.ContentType, file.FileName);
        }

        private static async Task<(List<CollegeResultRow> Rows, int PassCount, double AvgPct, int FlaggedCount)> QueryCollegeResults(
            SqlConnection conn, int collegeId, int? examId, string? search)
        {
            var where = new List<string> { "ea.CollegeId=@cid", "ea.Status IN ('Submitted','AutoSubmitted')" };
            if (examId.HasValue && examId.Value > 0) where.Add("ea.ExamId=@eid");
            if (!string.IsNullOrWhiteSpace(search))
                where.Add("(u.FirstName+' '+u.LastName LIKE @srch OR u.Email LIKE @srch OR u.RollNumber LIKE @srch OR e.Title LIKE @srch OR e.Subject LIKE @srch)");

            var sql = $@"
                SELECT ea.AttemptId, ea.ExamId, e.Title AS ExamTitle, e.Subject,
                       u.FirstName + ' ' + u.LastName AS StudentName, u.Email, ISNULL(u.RollNumber,'') AS RollNumber,
                       ea.Score, ea.TotalMarks, e.PassingMarks, ea.TabSwitchCount, ea.Status, ea.SubmittedAt
                FROM ExamAttempts ea
                INNER JOIN Exams e ON e.ExamId = ea.ExamId
                INNER JOIN Users u ON u.UserId = ea.StudentUserId
                WHERE {string.Join(" AND ", where)}
                ORDER BY ea.SubmittedAt DESC";

            var rows = new List<CollegeResultRow>();
            int passCount = 0, flaggedCount = 0;
            double pctSum = 0;

            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@cid", collegeId);
            if (examId.HasValue && examId.Value > 0) cmd.Parameters.AddWithValue("@eid", examId.Value);
            if (!string.IsNullOrWhiteSpace(search)) cmd.Parameters.AddWithValue("@srch", $"%{search}%");

            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                int score = r.GetInt32(r.GetOrdinal("Score"));
                int total = r.GetInt32(r.GetOrdinal("TotalMarks"));
                int passing = r.GetInt32(r.GetOrdinal("PassingMarks"));
                int tabs = r.GetInt32(r.GetOrdinal("TabSwitchCount"));
                bool passed = score >= passing;
                if (passed) passCount++;
                if (tabs > 0) flaggedCount++;
                if (total > 0) pctSum += (score * 100.0) / total;

                rows.Add(new CollegeResultRow(
                    r.GetInt32(0),
                    r.GetInt32(1),
                    r["ExamTitle"].ToString()!,
                    r["Subject"].ToString()!,
                    r["StudentName"].ToString()!,
                    r["Email"].ToString()!,
                    r["RollNumber"].ToString()!,
                    score,
                    total,
                    passing,
                    passed,
                    tabs,
                    r["Status"].ToString()!,
                    r["SubmittedAt"] == DBNull.Value ? null : Convert.ToDateTime(r["SubmittedAt"])
                ));
            }

            var avgPct = rows.Count > 0 ? Math.Round(pctSum / rows.Count, 1) : 0;
            return (rows, passCount, avgPct, flaggedCount);
        }

        public record CollegeResultRow(
            int AttemptId, int ExamId, string ExamTitle, string Subject,
            string StudentName, string Email, string RollNumber,
            int Score, int TotalMarks, int PassingMarks, bool Passed,
            int TabSwitchCount, string Status, DateTime? SubmittedAt);

        public record SetStatusRequest(string Status);
        public record CreateTeacherRequest(string FirstName, string LastName, string Email, string? Department, string? EmployeeCode, string? Phone, string? Password);
        public record CreateStudentRequest(string FirstName, string LastName, string Email, string? RollNumber, string? Course, string? Semester, string? Phone, string? Password);
        public record BulkCreateStudentsRequest(List<CreateStudentRequest> Students);
        public record UpdateCollegeSettingsRequest(string Name, string ContactEmail);

        // ── utility ─────────────────────────────────────────────────────────────
        private static string FormatRelative(DateTime dt)
        {
            var diff = DateTime.UtcNow - dt.ToUniversalTime();
            if (diff.TotalSeconds < 60) return "just now";
            if (diff.TotalMinutes < 60) return $"{(int)diff.TotalMinutes}m ago";
            if (diff.TotalHours < 24) return $"{(int)diff.TotalHours}h ago";
            if (diff.TotalDays < 7) return $"{(int)diff.TotalDays}d ago";
            return dt.ToString("MMM d");
        }
    }
}
