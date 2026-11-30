using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Cors;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Data.SqlClient;
using OnlineExaminationSystem.Server.Model.Auth.RegisterStudent;
using OnlineExaminationSystem.Server.Model.Entities;
using OnlineExaminationSystemAPI.Controllers;
using OnlineExaminationSystemAPI.Hubs;
using OnlineExaminationSystemAPI.Model.Auth.RegisterCollege;
using OnlineExaminationSystemAPI.Model.SuperAdmin;
using OnlineExaminationSystemAPI.Services;
using System.Data;
using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using static OnlineExaminationSystemAPI.Controllers.NotificationController;

namespace OnlineExaminationSystem.Server.Controllers
{
    [ApiController]
    [Route("api/user")]
    public class UsersController : Controller 
    {
        //public IActionResult Index()
        //{
        //    return View();
        //}
        private readonly IConfiguration _configuration;
        private readonly IHubContext<NotificationHub> _hub;
        private readonly IAuditLogService _audit;

        public UsersController(IConfiguration configuration, IHubContext<NotificationHub> hub, IAuditLogService audit)
        {
            _configuration = configuration;
            _hub = hub;
            _audit = audit;
        }
        // POST /api/auth/register/student
        [AllowAnonymous] // opt one action back out if needed
        [HttpGet("GetCollegename")]
        public async Task<IActionResult> GetCollegename()
        {
            var connectionString = _configuration["ConnectionStrings:ApplicationString"];
            var college = new List<object>();
            SqlConnection conn = new SqlConnection(connectionString);

            try
            {

                
                conn.Open();

                //Dictionary<string, string> sqlParameter = new Dictionary<string, string>();
                //sqlParameter.Add("democ", command.email);
                string query = "select CollegeId , Name from Colleges where ISNULL( isdeleted ,0)= 0 and IsActive=1";

                using var cmd = new SqlCommand(query, conn);

                

                using var reader = await cmd.ExecuteReaderAsync();

                while (await reader.ReadAsync())
                {
                    college.Add(new
                    {
                        id = reader["CollegeId"],
                        name = reader["Name"]
                    });
                }

                conn.Close();

                //var result = await _mediator.Send(command);
                //return result.Success ? Ok(result) : BadRequest(result);

            }
            catch(Exception ex)
            {

            }
            finally
            {
                conn.Close();
            }
            return Ok(college);
        }

        [Authorize(Roles = "CollegeAdmin")]
        [HttpGet("GetCollegeAdminData")]
        public async Task<IActionResult> GetCollegeAdminData()
        {

            var PendingTeacherApproval = new List<object>();
            var CAStat = new List<object>();
            var CAActivity = new List<object>();
            var UpcomingExam = new List<object>();
            string CollegeName = "";
            string adminName = "";
            string adminInitials = "";

            var connectionString = _configuration["ConnectionStrings:ApplicationString"];
            SqlConnection conn = new SqlConnection(connectionString);

            try
            {



                // use to fetch pending teacher approvial
                conn.Open();
                string query = "SELECT ROW_NUMBER() OVER (ORDER BY CreatedAt DESC) AS id, FirstName + ' ' + LastName AS fullname, Email, Department, CONCAT( DATEDIFF(DAY, CreatedAt, GETDATE()), ' days ', DATEDIFF(HOUR, CreatedAt, GETDATE()) % 24, ' hours ',DATEDIFF(MINUTE, CreatedAt, GETDATE()) % 60, ' minutes ago' ) AS requestedLabel FROM users WHERE role = 'teacher';";
                using var cmd = new SqlCommand(query, conn);
                using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    PendingTeacherApproval.Add(new
                    {
                        id = reader["id"],
                        fullname = reader["fullname"],
                        email = reader["email"],
                        department = reader["department"],
                        requestedLabel = reader["requestedLabel"]
                    });
                }
                conn.Close();


                // use to fetch stat 
                int totalteachercount = 0;
                int totalstudentcount = 0;
                conn.Open();
                string query1 = "select count(*) studentcount from users  where role='student'";
                using var cmd1 = new SqlCommand(query1, conn);
                using var reader1 = await cmd1.ExecuteReaderAsync();
                while (await reader1.ReadAsync())
                {
                    totalstudentcount = Convert.ToInt32( reader1["studentcount"]);
                }
                conn.Close();
                conn.Open();
                string query2 = "select count(*) teachercount from users  where role='teacher'";
                using var cmd2 = new SqlCommand(query2, conn);
                using var reader2 = await cmd2.ExecuteReaderAsync();
                while (await reader2.ReadAsync())
                {
                    totalteachercount = Convert.ToInt32( reader2["teachercount"]);
                }
                conn.Close();

                CAStat.Add(new
                {
                    icon = "🧑‍🏫",
                    iconColor = "orange",
                    value =Convert.ToString(totalteachercount),
                    label = "Total Teachers",
                    trendLabel = "4%",
                    trendDirection = "up"
                });
                CAStat.Add(new
                {
                    icon = "🎓",
                    iconColor = "blue",
                    value =Convert.ToString(totalstudentcount),
                    label = "Total Students",
                    trendLabel = "9%",
                    trendDirection = "up"
                });
               
                CAStat.Add(new
                {
                    icon = "📝",
                    iconColor = "green",
                    value =Convert.ToString(totalteachercount),
                    label = "Ongoing / Upcoming Exams",
                    trendLabel = "4%",
                    trendDirection = "up"
                });
                CAStat.Add(new
                {
                    icon = "✅",
                    iconColor = "purple",
                    value =Convert.ToString(totalteachercount),
                    label = "Pending Approvals",
                    trendLabel = "2%",
                    trendDirection = "down"
                });


                CAActivity.Add(new
                {
                    id = "",
                    icon = "",
                    iconColor = "green",
                    text = "",
                    boldText = "",
                    timeLabel = ""
                });


                UpcomingExam.Add(new
                {
                    id = "",
                    name = "",
                    meta = "green",
                    status = "Scheduled",
                    statusLabel = ""
                });





                // use to fetch pending teacher approvial
                conn.Open();

                string query3 = "select c.Name,(u.FirstName +' '+ u.LastName) FullName,u.FirstName,u.LastName from users u left join Colleges c on u.CollegeId = c.CollegeId where UserId=11";
                using var cmd3 = new SqlCommand(query3, conn);
                using var reader3 = await cmd3.ExecuteReaderAsync();
                while (await reader3.ReadAsync())
                {
                    CollegeName = Convert.ToString( reader3["Name"]);
                    adminName = Convert.ToString( reader3["FullName"]);
                    adminInitials = Convert.ToString(reader3["FirstName"])[0] +""+ Convert.ToString(reader3["LastName"])[0];
                }
                conn.Close();

            }
            catch (Exception ex)
            {

            }
            finally
            {
                conn.Close();
            }


            return Ok(new { CollegeName = CollegeName, PendingTeacherApproval = PendingTeacherApproval, CAStat = CAStat, CAActivity = CAActivity, UpcomingExam = UpcomingExam,  adminName = adminName, adminInitials= adminInitials });
        }

        [Authorize(Roles = "SuperAdmin")]
        [HttpGet("GetSuperAdminDashboard")]
        public async Task<SuperAdminDashboardDto> GetSuperAdminDashboard()
        {

            //await Task.Delay(3000);

            var connectionString = _configuration["ConnectionStrings:ApplicationString"];

            using var connection = new SqlConnection(connectionString);

            var result = new SuperAdminDashboardDto();
            CancellationToken cancellationToken = new CancellationToken();

            //using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            string adminName = "";
            string adminInitials = "";

            // 1. Stats
            var statsSql = @"
                SELECT
                    (SELECT COUNT(*) FROM Colleges) AS TotalColleges,
                    (SELECT COUNT(*) FROM Colleges c left join Status s on c.Status = s.StatusId WHERE s.Status = 'Active') AS ActiveColleges,
                    (SELECT COUNT(*) FROM Colleges c left join Status s on c.Status = s.StatusId WHERE s.Status = 'Pending') AS PendingCollegeApprovals,
                    (SELECT COUNT(*) FROM Users) AS TotalUsers,
                    (SELECT COUNT(*) FROM Users WHERE Role = 'Teacher') AS TotalTeachers,
                    (SELECT COUNT(*) FROM Users WHERE Role = 'Student') AS TotalStudents,
                    (SELECT COUNT(*) FROM Users WHERE Role = 'CollegeAdmin') AS TotalCollegeAdmin";

            using (var cmd = new SqlCommand(statsSql, connection))
            using (var reader = await cmd.ExecuteReaderAsync(cancellationToken))
            {
                if (await reader.ReadAsync(cancellationToken))
                {
                    result.Stats = new SuperAdminStatsDto
                    {
                        TotalColleges = reader.GetInt32(reader.GetOrdinal("TotalColleges")),
                        ActiveColleges = reader.GetInt32(reader.GetOrdinal("ActiveColleges")),
                        PendingCollegeApprovals = reader.GetInt32(reader.GetOrdinal("PendingCollegeApprovals")),
                        TotalUsers = reader.GetInt32(reader.GetOrdinal("TotalUsers")),
                        TotalTeachers = reader.GetInt32(reader.GetOrdinal("TotalTeachers")),
                        TotalStudents = reader.GetInt32(reader.GetOrdinal("TotalStudents")),
                        TotalCollegeAdmin = reader.GetInt32(reader.GetOrdinal("TotalCollegeAdmin"))
                    };
                }
            }

            // 2. Pending colleges
            //var pendingCollegesSql = @"
            //    SELECT TOP 5 Id, Name, AdminEmail, RegisteredAt
            //    FROM Colleges
            //    WHERE Status = 'Pending'
            //    ORDER BY RegisteredAt DESC";
            var pendingCollegesSql = @"SELECT top 5
    c.CollegeId,
    s.Status,
    c.Name,
    c.ContactEmail AS AdminEmail,
    c.CreatedAt AS RegisteredAt,
    c.Address,
    COUNT(u.UserId) AS UserCount
FROM Colleges c

LEFT JOIN Status s
    ON s.StatusId = c.Status

LEFT JOIN Users uadmin
    ON uadmin.CollegeId = c.CollegeId
    AND uadmin.Role = 'CollegeAdmin'

LEFT JOIN Users u
    ON u.CollegeId = c.CollegeId

WHERE ISNULL(c.IsDeleted, 0) = 0

GROUP BY
    c.CollegeId,
    s.Status,
    c.Name,
    c.ContactEmail,
    c.CreatedAt,
    c.Address

ORDER BY c.CreatedAt DESC;";

            using (var cmd = new SqlCommand(pendingCollegesSql, connection))
            using (var reader = await cmd.ExecuteReaderAsync(cancellationToken))
            {
                while (await reader.ReadAsync(cancellationToken))
                {
                    result.colleges.Add(new PendingCollegeDto
                    {
                        Id = reader.GetInt32(reader.GetOrdinal("CollegeId")),
                        Name = reader.GetString(reader.GetOrdinal("Name")),
                        AdminEmail = reader.GetString(reader.GetOrdinal("AdminEmail")),
                        location = reader.GetString(reader.GetOrdinal("Address")),
                        userCount = reader.GetInt32(reader.GetOrdinal("UserCount")),
                        status = reader.GetString(reader.GetOrdinal("Status")),
                        RegisteredAt = reader.GetDateTime(reader.GetOrdinal("RegisteredAt"))
                    });
                }
            }

            // 3. Recent activity
            //var recentActivitySql = @"
            //    SELECT TOP 10 Description, OccurredAt
            //    FROM AuditLogs
            //    ORDER BY OccurredAt DESC";
            var recentActivitySql = @"select top 10 AuditMasterId,PageName, Description,Type, CreatedAt from AuditLogs where ISNULL(isDeleted, 0) = 0 order by CreatedAt desc";

            using (var cmd = new SqlCommand(recentActivitySql, connection))
            using (var reader = await cmd.ExecuteReaderAsync(cancellationToken))
            {
                while (await reader.ReadAsync(cancellationToken))
                {
                    result.activity.Add(new RecentActivityDto
                    {
                        id = reader.GetInt32(reader.GetOrdinal("AuditMasterId")),
                        text = reader.GetString(reader.GetOrdinal("Description")),
                        iconColor = reader.GetString(reader.GetOrdinal("Type")) == "Error" ? "Red" : "Green",
                        Type = reader.GetString(reader.GetOrdinal("Type")) ,
                        boldText = reader.GetString(reader.GetOrdinal("PageName")),
                        timeLabel = reader.GetDateTime(reader.GetOrdinal("CreatedAt"))
                    });
                }
            }


            // use to fetch pending teacher approvial
            //conn.Open();

            string getdataforuseradminquery = "select c.Name,(u.FirstName +' '+ u.LastName) FullName,u.FirstName,u.LastName from users u left join Colleges c on u.CollegeId = c.CollegeId where UserId=11";
            using (var cmd = new SqlCommand(getdataforuseradminquery, connection))
            using (var reader = await cmd.ExecuteReaderAsync(cancellationToken))
            {
                while (await reader.ReadAsync(cancellationToken))
                {
                    //result.SupInfo.Add(new SuperAdminInfoDto
                    //{
                    //    Name = reader.GetString(reader.GetOrdinal("Name")),
                    //    FullName = reader.GetString(reader.GetOrdinal("FullName")),
                    //    FirstName = reader.GetString(reader.GetOrdinal("FirstName")),
                    //    LastName = reader.GetString(reader.GetOrdinal("LastName")),
                    //    adminInitials = Convert.ToString(reader.GetString(reader.GetOrdinal("FirstName"))[0] + "" + reader.GetString(reader.GetOrdinal("LastName"))[0])
                    //});
                    result.adminName = reader.GetString(reader.GetOrdinal("FullName"));
                    result.adminInitials = Convert.ToString(reader.GetString(reader.GetOrdinal("FirstName"))[0] + "" + reader.GetString(reader.GetOrdinal("LastName"))[0]);
                    
                }
            }
            //using var cmd3 = new SqlCommand(query3, conn);
            //using var reader3 = await cmd3.ExecuteReaderAsync();
            //while (await reader3.ReadAsync())
            //{
            //    CollegeName = Convert.ToString(reader3["Name"]);
            //    adminName = Convert.ToString(reader3["FullName"]);
            //    adminInitials = Convert.ToString(reader3["FirstName"])[0] + "" + Convert.ToString(reader3["LastName"])[0];
            //}
            //conn.Close();


            return result;
        }

        [Authorize(Roles = "SuperAdmin")]
        [HttpGet("GetCollegeDataForAdmin")]
        public async Task<IActionResult> GetCollegeDataForSuperAdmin() 
        {

            var colleges = new List<object>();

            var connectionString = _configuration["ConnectionStrings:ApplicationString"];
            SqlConnection conn = new SqlConnection(connectionString);


            // use to fetch pending teacher approvial
            conn.Open();
            string query = "SELECT\r\n    c.CollegeId AS id,\r\n    c.Name AS name,\r\n    c.Code AS code,\r\n    c.ContactEmail AS adminEmail,\r\n\r\n    COUNT(CASE WHEN u.Role = 'Teacher' THEN 1 END) AS teacherCount,\r\n    COUNT(CASE WHEN u.Role = 'Student' THEN 1 END) AS studentCount,\r\n\r\n    s.Status AS status,\r\n    c.CreatedAt AS createdDate\r\n\r\nFROM Colleges c\r\n\r\nLEFT JOIN Users u\r\n    ON u.CollegeId = c.CollegeId\r\n\r\nLEFT JOIN Status s\r\n    ON s.StatusId = c.Status\r\n\r\nGROUP BY\r\n    c.CollegeId,\r\n    c.Name,\r\n    c.Code,\r\n    c.ContactEmail,\r\n    s.Status,\r\n    c.CreatedAt\r\n\r\nORDER BY c.CollegeId;";
            using var cmd = new SqlCommand(query, conn);
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                colleges.Add(new
                {
                    id = reader["id"],
                    name = reader["name"],
                    code = reader["code"],
                    adminEmail = reader["adminEmail"],
                    teacherCount = reader["teacherCount"],
                    studentCount = reader["studentCount"],
                    status = reader["status"],
                    createdDate = reader["createdDate"]
                });
            }
            conn.Close();


            return Ok(colleges);



            //return Ok();
        }


        [Authorize(Roles = "SuperAdmin")]
        [HttpGet("colleges-stats")]
        public async Task<IActionResult> collegesstats()
        {

            var colleges = new List<object>();

            var connectionString = _configuration["ConnectionStrings:ApplicationString"];
            SqlConnection conn = new SqlConnection(connectionString);


            // use to fetch pending teacher approvial
            conn.Open();
            string query = "SELECT\r\n    COUNT(*) AS totalColleges,\r\n\r\n    COUNT(CASE WHEN c.Status = 2 THEN 1 END) AS activeColleges,\r\n\r\n    COUNT(CASE WHEN c.Status = 1 THEN 1 END) AS pendingColleges,\r\n\r\n    COUNT(CASE WHEN c.Status = 5 THEN 1 END) AS suspendedColleges\r\n\r\nFROM Colleges c\r\nWHERE ISNULL(c.IsDeleted, 0) = 0;";
            using var cmd = new SqlCommand(query, conn);
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                colleges.Add(new
                {
                    totalColleges = reader["totalColleges"],
                    activeColleges = reader["activeColleges"],
                    pendingColleges = reader["pendingColleges"],
                    suspendedColleges = reader["suspendedColleges"]
                });
            }
            conn.Close();


            return Ok(colleges);



            //return Ok();
        }



        [Authorize(Roles = "SuperAdmin")]
        [HttpPost("collegesData-Save")]
        public async Task<IActionResult> SaveCollgeData([FromBody] RegisterCollegeModel registerCollegeData)
        {


            try
            {

                var colleges = new List<object>();

                var connectionString = _configuration["ConnectionStrings:ApplicationString"];
                SqlConnection conn = new SqlConnection(connectionString);


                var query3 = @"DECLARE @CollegeId INT;


    /* =========================================================
       1. CHECK IF EMAIL ALREADY EXISTS
       ========================================================= */

    IF EXISTS (
        SELECT 1
        FROM Users
        WHERE Email = @AdminEmail
    )
    BEGIN
        THROW 50001, 'Email already exists.', 1;
    END;


    /* =========================================================
       2. INSERT COLLEGE
       ========================================================= */

    INSERT INTO Colleges
    (
        Name,
        Code,
        Address,
        ContactEmail,
        IsActive,
        Status,
        CreatedAt,
        IsDeleted
    )
    VALUES
    (
        @collegeName,
        @collegeCode,
        @collegeaddress,
        @AdminEmail,
        1,
        1,              -- Pending
        SYSUTCDATETIME(),
        0
    );

    SET @CollegeId = SCOPE_IDENTITY();


    /* =========================================================
       3. INSERT COLLEGE DETAILS
       ========================================================= */

    INSERT INTO CollegesDetails
    (
        CollegeId,
        academicYearStart,
        adminName,
        adminPhone,
        affiliatedUniversity,
        city,
        country,
        designation,
        establishedYear,
        expectedStudentCount,
        expectedTeacherCount,
        institutionType,
        logoFileId,
        notes,
        [plan],
        postalCode,
        state,
        supportEmail,
        timeZone,
        trialPeriod,
        website,
        CreatedAt,
        IsDeleted
    )
    VALUES
    (
        @CollegeId,
        @academicYearStart,
        @adminName,
        @adminPhone,
        @affiliatedUniversity,
        @city,
        @country,
        @designation,
        @establishedYear,
        @expectedStudentCount,
        @expectedTeacherCount,
        @institutionType,
        @logoFileId,
        @notes,
        @plan,
        @postalCode,
        @state,
        @supportEmail,
        @timeZone,
        @trialPeriod,
        @website,
        @CreatedAt,
        0
    );


    /* =========================================================
       4. INSERT ADMIN USER
       ========================================================= */

    INSERT INTO Users
    (
        CollegeId,
        Role,
        FirstName,
        LastName,
        Email,
        PasswordHash,
        Status,
        ApprovedAt,
        CreatedAt
    )
    VALUES
    (
        @CollegeId,
        'CollegeAdmin',
        @adminName,
        '',
        @AdminEmail,
        @PasswordHash,
        1,                  -- Pending
        @ApprovedAt,
        @CreatedAt
    );

    ";






                await conn.OpenAsync();
                using var cmd2 = new SqlCommand(query3, conn);
                cmd2.Parameters.AddWithValue("@AdminEmail", registerCollegeData.adminEmail);
                cmd2.Parameters.AddWithValue("@collegeName", registerCollegeData.collegeName);
                cmd2.Parameters.AddWithValue("@collegeCode", registerCollegeData.collegeCode);
                cmd2.Parameters.AddWithValue("@collegeaddress", registerCollegeData.address);
                if(registerCollegeData.academicYearStart == "")
                    cmd2.Parameters.AddWithValue("@academicYearStart", DBNull.Value);
                else
                    cmd2.Parameters.AddWithValue("@academicYearStart", registerCollegeData.academicYearStart);
                cmd2.Parameters.AddWithValue("@adminName", registerCollegeData.adminName);
                cmd2.Parameters.AddWithValue("@adminPhone", registerCollegeData.adminPhone);
                cmd2.Parameters.AddWithValue("@affiliatedUniversity", registerCollegeData.affiliatedUniversity);
                cmd2.Parameters.AddWithValue("@city", registerCollegeData.city);
                cmd2.Parameters.AddWithValue("@country", registerCollegeData.country);
                cmd2.Parameters.AddWithValue("@designation", registerCollegeData.designation);
                cmd2.Parameters.AddWithValue("@establishedYear", registerCollegeData.establishedYear);
                cmd2.Parameters.AddWithValue("@expectedStudentCount", registerCollegeData.expectedStudentCount);
                cmd2.Parameters.AddWithValue("@expectedTeacherCount", registerCollegeData.expectedTeacherCount);
                cmd2.Parameters.AddWithValue("@institutionType", registerCollegeData.institutionType);
                cmd2.Parameters.AddWithValue("@logoFileId", DBNull.Value);
                cmd2.Parameters.AddWithValue("@notes", registerCollegeData.notes);
                cmd2.Parameters.AddWithValue("@plan", registerCollegeData.plan);
                cmd2.Parameters.AddWithValue("@postalCode", registerCollegeData.postalCode);
                cmd2.Parameters.AddWithValue("@state", registerCollegeData.state);
                cmd2.Parameters.AddWithValue("@supportEmail", registerCollegeData.supportEmail);
                cmd2.Parameters.AddWithValue("@timeZone", registerCollegeData.timeZone);
                cmd2.Parameters.AddWithValue("@trialPeriod", DBNull.Value);
                cmd2.Parameters.AddWithValue("@website", registerCollegeData.website);
                cmd2.Parameters.AddWithValue("@CreatedAt", DateTime.Now);
                cmd2.Parameters.AddWithValue("@PasswordHash", DBNull.Value);
                cmd2.Parameters.AddWithValue("@ApprovedAt", DBNull.Value);
                //using var reader = await cmd.ExecuteReaderAsync();
                int isDataCount = await cmd2.ExecuteNonQueryAsync();
                if (isDataCount > 0)
                {
                    conn.Close();
                    return Ok(new { success = true, data = "", errorMessage = "" });
                }
                conn.Close();


                return Ok(new { success = true, data = "", errorMessage = "" });

            }
            catch (Exception ex)
            {
                return Ok(new { success = false, data = "", errorMessage = ex.Message });
            }


            //return Ok();
        }




        [Authorize(Roles = "SuperAdmin")]
        [HttpGet("Userstats")]
        public async Task<IActionResult> GetUsersStats()
        {

            var UserData = new List<object>();

            var connectionString = _configuration["ConnectionStrings:ApplicationString"];
            SqlConnection conn = new SqlConnection(connectionString);


            // use to fetch pending teacher approvial
            conn.Open();
            string query = "SELECT\r\n    COUNT(*) AS totalUsers,\r\n\r\n    SUM(CASE\r\n        WHEN Role = 'CollegeAdmin' THEN 1\r\n        ELSE 0\r\n    END) AS collegeAdmins,\r\n\r\n    SUM(CASE\r\n        WHEN Role = 'Teacher' THEN 1\r\n        ELSE 0\r\n    END) AS teachers,\r\n\r\n    SUM(CASE\r\n        WHEN Role = 'Student' THEN 1\r\n        ELSE 0\r\n    END) AS students,\r\n\r\n    SUM(CASE\r\n        WHEN Status = 1 THEN 1\r\n        ELSE 0\r\n    END) AS pendingApproval\r\n\r\nFROM Users;";
            using var cmd = new SqlCommand(query, conn);
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                UserData.Add(new
                {
                    totalUsers = reader["totalUsers"],
                    collegeAdmins = reader["collegeAdmins"],
                    teachers = reader["teachers"],
                    students = reader["students"],
                    pendingApproval = reader["pendingApproval"]
                });
            }
            conn.Close();


            return Ok(UserData);



            //return Ok();
        }
        [Authorize(Roles = "SuperAdmin")]
        [HttpGet("usersInfo")]
        public async Task<IActionResult> GetusersInfo()
        {

            var UserData = new List<object>();

            var connectionString = _configuration["ConnectionStrings:ApplicationString"];
            SqlConnection conn = new SqlConnection(connectionString);


            // use to fetch pending teacher approvial
            conn.Open();
            string query = "select userid,(firstname +' '+ lastname) userName,email,role,clg.name,sts.status,us.CreatedAt \r\nfrom Users  us\r\nleft join Colleges   clg\r\non clg.collegeid = us.collegeid\r\nleft join Status sts\r\non us.status = sts.statusid";
            using var cmd = new SqlCommand(query, conn);
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                UserData.Add(new
                {
                    id = reader["userid"],
                    name = reader["userName"],
                    email = reader["email"],
                    role = reader["role"],
                    collegeName = reader["name"],
                    status = reader["status"],
                    lastLogin = reader["CreatedAt"]
                });
                //UserData.Add(new
                //{
                //    id = reader["totalColleges"],
                //    name = reader["activeColleges"],
                //    email = reader["pendingColleges"],
                //    role = reader["suspendedColleges"],
                //    collegeName = "collegename2",
                //    status = reader["suspendedColleges"],
                //    lastLogin = reader["suspendedColleges"]
                //});
            }
            conn.Close();


            return Ok(UserData);



            //return Ok();
        }





        [Authorize(Roles = "SuperAdmin")]
        [HttpGet("audit-logsstats")]
        public async Task<IActionResult> GetAuditLogStat()
        {

            var AuditLogStatData = new List<object>();

            var connectionString = _configuration["ConnectionStrings:ApplicationString"];
            SqlConnection conn = new SqlConnection(connectionString);


            // use to fetch pending teacher approvial
            conn.Open();
            string query = @"SELECT
    COUNT(CASE
        WHEN CAST(CreatedAt AS DATE) = CAST(GETDATE() AS DATE)
        THEN 1
    END) AS eventsToday,

    COUNT(CASE
        WHEN Type LIKE '%Failed%' OR PageName LIKE '%Failed%'
        THEN 1
    END) AS failedLogins,

    COUNT(CASE
        WHEN Type LIKE '%Critical%' OR PageName LIKE '%Error%'
        THEN 1
    END) AS criticalAlerts,

    (
        SELECT COUNT(*)
        FROM RefreshTokens
        WHERE IsRevoked = 0
          AND ExpiresAt > SYSUTCDATETIME()
    ) AS activeSessions

FROM AuditLogs
WHERE ISNULL(isDeleted, 0) = 0;";
            using var cmd = new SqlCommand(query, conn);
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                AuditLogStatData.Add(new
                {
                    eventsToday = reader["eventsToday"],
                    failedLogins = reader["failedLogins"],
                    criticalAlerts = reader["criticalAlerts"],
                    activeSessions = reader["activeSessions"]
                });
            }
            conn.Close();


            return Ok(AuditLogStatData);
        }

        [Authorize(Roles = "SuperAdmin")]
        [HttpGet("audit-logsData")]
        public async Task<IActionResult> GetAuditLogData()
        {

            var AuditLogData = new List<object>();

            var connectionString = _configuration["ConnectionStrings:ApplicationString"];
            SqlConnection conn = new SqlConnection(connectionString);


            conn.Open();
            string query = @"SELECT
    CAST(AL.AuditMasterId AS NVARCHAR(50)) AS id,

    CASE
        WHEN AL.Type LIKE '%Critical%' OR AL.PageName LIKE '%Error%' THEN '🚨'
        WHEN AL.Type LIKE '%Failed%' THEN '⚠️'
        WHEN AL.Type LIKE '%Login%' OR AL.Type LIKE '%Logout%' THEN '🔐'
        WHEN AL.Type LIKE '%Security%' OR AL.Type LIKE '%Password%' THEN '🛡️'
        WHEN AL.Type LIKE '%College%' THEN '🏫'
        WHEN AL.Type LIKE '%User%' THEN '👥'
        WHEN AL.Type LIKE '%System%' OR AL.Type LIKE '%Settings%' THEN '⚙️'
        ELSE '📋'
    END AS icon,

    CASE
        WHEN AL.Type LIKE '%Critical%' OR AL.PageName LIKE '%Error%' THEN 'Critical'
        WHEN AL.Type LIKE '%Failed%' OR AL.Type LIKE '%Warning%' THEN 'Warning'
        ELSE 'Info'
    END AS severity,

    AL.PageName AS action,

    AL.Description AS detail,

    CASE
        WHEN AL.Type IN ('Authentication', 'Login', 'FailedLogin', 'Logout') THEN 'Authentication'
        WHEN AL.Type LIKE '%College%' THEN 'Colleges'
        WHEN AL.Type LIKE '%User%' THEN 'Users'
        WHEN AL.Type LIKE '%Billing%' THEN 'Billing'
        WHEN AL.Type LIKE '%Security%' OR AL.Type LIKE '%Password%' OR AL.Type LIKE '%Critical%' THEN 'Security'
        ELSE 'Security'
    END AS category,

    CASE
        WHEN U.Role = 'SuperAdmin' THEN 'SuperAdmin'
        WHEN U.Role = 'CollegeAdmin' THEN 'College Admin'
        WHEN U.Role = 'Teacher' THEN 'Teacher'
        WHEN U.Role = 'Student' THEN 'Student'
        ELSE 'System'
    END AS actorTag,

    CASE
        WHEN CAST(AL.CreatedAt AS DATE) = CAST(GETDATE() AS DATE)
        THEN 'Today, ' + FORMAT(AL.CreatedAt, 'hh:mm tt')
        WHEN CAST(AL.CreatedAt AS DATE) = DATEADD(DAY, -1, CAST(GETDATE() AS DATE))
        THEN 'Yesterday, ' + FORMAT(AL.CreatedAt, 'hh:mm tt')
        ELSE FORMAT(AL.CreatedAt, 'dd MMM yyyy, hh:mm tt')
    END AS time,

    CONVERT(NVARCHAR(30), AL.CreatedAt, 127) AS createdAt

FROM AuditLogs AL

LEFT JOIN Users U
    ON AL.Description LIKE '%' + U.Email + '%'

WHERE ISNULL(AL.isDeleted, 0) = 0

ORDER BY AL.CreatedAt DESC;";
            using var cmd = new SqlCommand(query, conn);
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                AuditLogData.Add(new
                {
                    id = reader["id"],
                    icon = reader["icon"],
                    severity = reader["severity"],
                    action = reader["action"],
                    detail = reader["detail"],
                    category = reader["category"],
                    actorTag = reader["actorTag"],
                    time = reader["time"],
                    createdAt = reader["createdAt"]
                });
            }
            conn.Close();


            return Ok(AuditLogData);
        }




        [Authorize(Roles = "SuperAdmin")]
        [HttpGet("notifications-stats")]
        public async Task<IActionResult> GetNotificationStat()
        {

            var NotificationStat = new List<object>();

            var connectionString = _configuration["ConnectionStrings:ApplicationString"];
            SqlConnection conn = new SqlConnection(connectionString);


            conn.Open();
            string query = "SELECT\r\n    COUNT(CASE\r\n        WHEN IsRead = 0 THEN 1\r\n    END) AS unread,\r\n\r\n    COUNT(CASE\r\n        WHEN Type = 'Critical' THEN 1\r\n    END) AS critical,\r\n\r\n    COUNT(CASE\r\n        WHEN Type = 'ApprovalRequest' THEN 1\r\n    END) AS approvalRequests,\r\n\r\n    COUNT(CASE\r\n        WHEN CAST(CreatedAt AS DATE) = CAST(GETDATE() AS DATE)\r\n        THEN 1\r\n    END) AS today\r\n\r\nFROM Notifications\r\nWHERE ISNULL(IsDeleted, 0) = 0;";
            using var cmd = new SqlCommand(query, conn);
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                NotificationStat.Add(new
                {
                    unread = reader["unread"],
                    critical = reader["critical"],
                    approvalRequests = reader["approvalRequests"],
                    today = reader["today"]
                });
            }
            conn.Close();


            return Ok(NotificationStat);
        }



        [Authorize(Roles = "SuperAdmin")]
        [HttpGet("notifications")]
        public async Task<IActionResult> GetNotification()
        {

            var Notification = new List<object>();

            var connectionString = _configuration["ConnectionStrings:ApplicationString"];
            SqlConnection conn = new SqlConnection(connectionString);


            conn.Open();
            string query = "SELECT\r\n    CAST(NotificationId AS NVARCHAR(50)) AS id,\r\n\r\n    Type AS type,\r\n\r\n    Title AS title,\r\n\r\n    Detail AS detail,\r\n\r\n    CASE\r\n        WHEN CAST(CreatedAt AS DATE) = CAST(GETDATE() AS DATE)\r\n        THEN 'Today, ' + FORMAT(CreatedAt, 'hh:mm tt')\r\n\r\n        WHEN CAST(CreatedAt AS DATE) =\r\n             DATEADD(DAY, -1, CAST(GETDATE() AS DATE))\r\n        THEN 'Yesterday, ' + FORMAT(CreatedAt, 'hh:mm tt')\r\n\r\n        ELSE FORMAT(CreatedAt, 'dd MMM yyyy, hh:mm tt')\r\n    END AS time,\r\n\r\n    CAST(CASE WHEN IsRead = 0 THEN 1 ELSE 0 END AS BIT) AS unread,\r\n\r\n    PrimaryAction AS primaryAction\r\n\r\nFROM Notifications\r\n\r\nWHERE ISNULL(IsDeleted, 0) = 0\r\n\r\nORDER BY CreatedAt DESC;";
            using var cmd = new SqlCommand(query, conn);
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                Notification.Add(new
                {
                    id = reader["id"],
                    type = reader["type"],
                    title = reader["title"],
                    detail = reader["detail"],
                    time = reader["time"],
                    unread = reader["unread"],
                    primaryAction = reader["primaryAction"]
                });
            }
            conn.Close();


            return Ok(Notification);
        }

        [Authorize(Roles = "SuperAdmin")]
        [HttpGet("notifications-preferences")]
        public async Task<IActionResult> GetNotificationpreferences()
        {

            var Notificationpreferences = new List<object>();

            var connectionString = _configuration["ConnectionStrings:ApplicationString"];
            SqlConnection conn = new SqlConnection(connectionString);


            conn.Open();
            string query = "SELECT\r\n    CAST(PreferenceId AS NVARCHAR(50)) AS id,\r\n\r\n    Label AS label,\r\n\r\n    Hint AS hint,\r\n\r\n    Enabled AS enabled\r\n\r\nFROM NotificationPreferences\r\n\r\nORDER BY PreferenceId;";
            using var cmd = new SqlCommand(query, conn);
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                Notificationpreferences.Add(new
                {
                    id = reader["id"],
                    label = reader["label"],
                    hint = reader["hint"],
                    enabled = reader["enabled"]
                });
            }
            conn.Close();


            return Ok(Notificationpreferences);
        }




        [Authorize(Roles = "SuperAdmin")]
        [HttpPost("SaveCollegeStatusData")]
        public async Task<IActionResult> SaveCollegeStatusData([FromBody] JsonObject collegestatusdata)
        {


            try
            {

                //string id = collegestatusdata["collegeid"]?.GetValue<string>() ?? "";

                var connectionString = _configuration["ConnectionStrings:ApplicationString"];
                SqlConnection conn = new SqlConnection(connectionString);

                int collegeid = collegestatusdata["id"]?.GetValue<int>() ?? 0;
                string collegestatus = collegestatusdata["status"]?.GetValue<string>() ?? "";

                if (collegeid != 0 && collegestatus != "")
                {
                    int statusid = 1;

                    if (collegestatus == "approve")
                    {
                        statusid = 2;
                    }
                    if (collegestatus == "reject")
                    {
                        statusid = 4;
                    }
                    if (collegestatus == "suspend")
                    {
                        statusid = 5;
                    }
                    if (collegestatus == "reactivate")
                    {
                        statusid = 2;
                    }
                    if (collegestatus == "edit")
                    {
                        statusid = 1;
                    }





                    var queryforupdatestatus = @"update Colleges set Status = @statusid where CollegeId = @Collegeid";
                    var queryforupdateactive = @"update Colleges set IsActive = @isactiveid where CollegeId = @Collegeid";






                    await conn.OpenAsync();
                    using var cmd2 = new SqlCommand(queryforupdatestatus, conn);

                    cmd2.Parameters.AddWithValue("@statusid", statusid);
                    cmd2.Parameters.AddWithValue("@Collegeid", collegeid);
                    //cmd2.Parameters.AddWithValue("@isactiveid", 1);
                    //using var reader = await cmd.ExecuteReaderAsync();
                    int isDataCount = await cmd2.ExecuteNonQueryAsync();
                    if (isDataCount > 0)
                    {
                        conn.Close();
                        await _audit.LogAsync("College Status Updated", $"SuperAdmin updated college #{collegeid} status to '{collegestatus}'", "Colleges");
                        return Ok(new { success = true, data = "", errorMessage = "" });
                    }



                }

                return Ok(new { success = false, data = "", errorMessage = "College status is not update. Please try after some time." });
            }
            catch(Exception ex)
            {
                return Ok(new { success = false, data = "", errorMessage = $"College status is not update. {ex.Message}" });
            }

        }




        [Authorize(Roles = "SuperAdmin")]
        [HttpPost("SaveUserStatusData")]
        public async Task<IActionResult> SaveUserStatusData([FromBody] JsonObject Userstatusdata)
        {


            try
            {

                //string id = collegestatusdata["collegeid"]?.GetValue<string>() ?? "";

                var connectionString = _configuration["ConnectionStrings:ApplicationString"];
                SqlConnection conn = new SqlConnection(connectionString);

                int Userid = Userstatusdata["id"]?.GetValue<int>() ?? 0;
                string Userstatus = Userstatusdata["status"]?.GetValue<string>() ?? "";

                if (Userid != 0 && Userstatus != "")
                {
                    int statusid = 1;

                    if (Userstatus == "approve")
                    {
                        statusid = 2;
                    }
                    if (Userstatus == "reject")
                    {
                        statusid = 4;
                    }
                    if (Userstatus == "suspend")
                    {
                        statusid = 5;
                    }
                    if (Userstatus == "reactivate")
                    {
                        statusid = 2;
                    }
                    if (Userstatus == "edit")
                    {
                        statusid = 1;
                    }





                    var queryforupdatestatus = @"update users set Status = @statusid where UserId = @userid";
                    //var queryforupdateactive = @"update Colleges set IsActive = @isactiveid where CollegeId = @Collegeid";






                    await conn.OpenAsync();
                    using var cmd2 = new SqlCommand(queryforupdatestatus, conn);

                    cmd2.Parameters.AddWithValue("@statusid", statusid);
                    cmd2.Parameters.AddWithValue("@userid", Userid);
                    //cmd2.Parameters.AddWithValue("@isactiveid", 1);
                    //using var reader = await cmd.ExecuteReaderAsync();
                    int isDataCount = await cmd2.ExecuteNonQueryAsync();
                    if (isDataCount > 0)
                    {
                        conn.Close();
                        await _audit.LogAsync("User Status Updated", $"SuperAdmin updated user #{Userid} status to '{Userstatus}'", "Users");
                        return Ok(new { success = true, data = "", errorMessage = "" });
                    }



                }

                return Ok(new { success = false, data = "", errorMessage = "User status is not update. Please try after some time." });
            }
            catch (Exception ex)
            {
                return Ok(new { success = false, data = "", errorMessage = $"User status is not update. {ex.Message}" });
            }

        }


        [Authorize]
        [HttpGet("searchUserName")]
        public async Task<IActionResult> searchUserName(string q="")
        {

            try
            {

                var UserData = new List<object>();

                var connectionString = _configuration["ConnectionStrings:ApplicationString"];
                SqlConnection conn = new SqlConnection(connectionString);


                conn.Open();
                string query = "";

                if (q != "")
                {
                    query = $"select UserId,role,(FirstName +' '+ LastName) as fullname,Email from users where FirstName like @Name or LastName like @Name or role like @Name";
                }
                else
                {
                    query = $"select UserId,role,(FirstName +' '+ LastName) as fullname,Email from users";
                }




                using var cmd = new SqlCommand(query, conn);
                cmd.Parameters.AddWithValue("@Name", $"%{q}%");
                using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    UserData.Add(new
                    {
                        id = reader["UserId"],
                        role = reader["role"],
                        name = reader["fullname"],
                        Email = reader["Email"]
                    });
                }
                conn.Close();


                return Ok(UserData);
                //return Ok(new { success = true, data = UserData, errorMessage = "" });
            }
            catch(Exception ex)
            {
                return Ok(new { success = false, data = "", errorMessage = $"Some thing went wrong while get user name. {ex.Message}" });
            }

            
        }




        [Authorize(Roles = "SuperAdmin")]
        [HttpPost("notifications-send-user")]
        public async Task<IActionResult> SendNotification([FromBody] JsonObject notificationdata)
        {


            try
            {
                NotificationController _NotificationController = new NotificationController(_hub);

                //int Userid = notificationdata["id"]?.GetValue<int>() ?? 0;
                string audience = notificationdata["audience"]?.GetValue<string>() ?? "";
                string detail = notificationdata["detail"]?.GetValue<string>() ?? "";
                bool showFlash = notificationdata["showFlash"]?.GetValue<Boolean>() ?? false;
                string title = notificationdata["title"]?.GetValue<string>() ?? "";
                string type = notificationdata["type"]?.GetValue<string>() ?? "";


                List<int> UserIds = notificationdata["userIds"]?.Deserialize<List<int>>() ?? new List<int>();


                foreach(int userid in UserIds)
                {
                    var req = new SendToUserRequest(
                        UserId: Convert.ToString(userid),
                        Message: Convert.ToString(detail),
                        Title: Convert.ToString(title)
                    );


                    var responcedata = _NotificationController.SendToUser(req);

                }



                return Ok(new { success = false, data = "", errorMessage = "User status is not update. Please try after some time." });
            }
            catch (Exception ex)
            {
                return Ok(new { success = false, data = "", errorMessage = $"User status is not update. {ex.Message}" });
            }

        }


    }
}
