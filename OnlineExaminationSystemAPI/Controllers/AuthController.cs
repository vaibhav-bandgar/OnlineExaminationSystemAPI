//using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;
using Microsoft.VisualBasic;
using OnlineExaminationSystem.Server.Interfaces;
using OnlineExaminationSystem.Server.Model.Auth;
using OnlineExaminationSystem.Server.Model.Auth.Login;
using OnlineExaminationSystem.Server.Model.Auth.RegisterStudent;
using OnlineExaminationSystem.Server.Model.Auth.RegisterTeacher;
using OnlineExaminationSystem.Server.Model.Entities;
using OnlineExaminationSystemAPI.Auth;
using OnlineExaminationSystemAPI.Controllers;
using OnlineExaminationSystemAPI.Hubs;
using OnlineExaminationSystemAPI.Model.Auth.Dtos;
using OnlineExaminationSystemAPI.Model.Auth.Login;
using OnlineExaminationSystemAPI.Model.Auth.RefreshToken;
using OnlineExaminationSystemAPI.Model.Auth.user;
using OnlineExaminationSystemAPI.Security;
using OnlineExaminationSystemAPI.Services;
using Org.BouncyCastle.Asn1.Ocsp;
using Org.BouncyCastle.Crypto.Generators;
using System.Dynamic;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using static System.Runtime.InteropServices.JavaScript.JSType;
using Forgotpasswordmailsend = OnlineExaminationSystemAPI.Model.Auth.Login.Forgotpasswordmailsend;
using LoginRequest = OnlineExaminationSystemAPI.Model.Auth.Login.LoginRequest;
using RefreshRequest = OnlineExaminationSystemAPI.Model.Auth.RefreshToken.RefreshRequest;

namespace OnlineExaminationSystem.Server.Controllers
{
    [ApiController]
    [Route("api/auth")]
    public class AuthController : Controller
    {
        //private readonly IMediator _mediator;

        //public AuthController(IMediator mediator)
        //{
        //    _mediator = mediator;
        //}
        private readonly IConfiguration _configuration;
        private readonly IUserRepository _userRepository;
        private readonly IRefreshTokenRepository _refreshTokenRepository;
        private readonly JwtService _jwtService;
        private readonly JwtSettings _jwtSettings;
        private readonly IHubContext<NotificationHub> _hub;
        private readonly EmailService _emailService;
        private readonly IAuditLogService _audit;

        public AuthController(IConfiguration configuration, 
            IUserRepository userRepository,
        IRefreshTokenRepository refreshTokenRepository,
        JwtService jwtService,
        IOptions<JwtSettings> jwtSettings,
        EmailService emailService,
        IHubContext<NotificationHub> hub,
        IAuditLogService audit)
        {
            _configuration = configuration;
            _userRepository = userRepository;
            _refreshTokenRepository = refreshTokenRepository;
            _jwtService = jwtService;
            _jwtSettings = jwtSettings.Value;
            _emailService = emailService;
            _hub = hub;
            _audit = audit;
        }

        // POST /api/auth/register/student
        [AllowAnonymous] // opt one action back out if needed
        [HttpPost("register/student")]
        public async Task<IActionResult> RegisterStudent([FromBody] RegisterStudentCommand command)
        {
            var connectionString = _configuration["ConnectionStrings:ApplicationString"];
            var college = new List<object>();
            SqlConnection conn = new SqlConnection(connectionString);
            try
            {
                conn.Open();
                //use for check email allready use or not
                string emailquery = "select * from users where email ='"+ command.email + "'";
                using var cmd1 = new SqlCommand(emailquery, conn);
                var reader = await cmd1.ExecuteReaderAsync();
                //int ismailContain = await cmd1.ExecuteReaderAsync();
                if (reader.Read())
                {
                    conn.Close();
                    return Ok(new { success = false, data = "", errorMessage = "Email allready register." });
                }
                conn.Close();


                // During registration
                var hasher = new PasswordHasher();
                string hashedPassword = hasher.HashPassword(command.password);
                // Store hashedPassword in Users.PasswordHash column
            
                string query1 = "insert into Users (collegeid,role,firstname,lastname,dbo,gender,phonenumber,rollnumber,course,semester,email,passwordhash,CreatedAt) " +
                     "OUTPUT INSERTED.userid values (@collegeId,@Role,@firstName,@lastName,@dob,@gender,@phone,@rollNumber,@course,@semester,@email,@hashedPassword,@CurrentDate)";

                
                //conn.Open();
                await conn.OpenAsync();
                using var cmd2 = new SqlCommand(query1, conn);

                cmd2.Parameters.AddWithValue("@collegeId", command.collegeId);
                cmd2.Parameters.AddWithValue("@Role", "Student");
                cmd2.Parameters.AddWithValue("@firstName", command.firstName);
                cmd2.Parameters.AddWithValue("@lastName", command.lastName);
                cmd2.Parameters.AddWithValue("@dob", command.dob);
                cmd2.Parameters.AddWithValue("@gender", command.gender);
                cmd2.Parameters.AddWithValue("@phone", command.phone);
                cmd2.Parameters.AddWithValue("@rollNumber", command.rollNumber);
                cmd2.Parameters.AddWithValue("@course", command.course);
                cmd2.Parameters.AddWithValue("@semester", command.semester);
                cmd2.Parameters.AddWithValue("@email", command.email);
                cmd2.Parameters.AddWithValue("@hashedPassword", hashedPassword);
                cmd2.Parameters.AddWithValue("@CurrentDate", DateTime.Now);

                int userId = Convert.ToInt32(await cmd2.ExecuteScalarAsync());
                conn.Close();
                if (userId != 0)
                {
                    var query3 = @"
                    INSERT INTO StudentProfiles
                    (
                        UserId,
                        RollNumber
                    )
                    VALUES
                    (
                        @userId,
                        @rollNumber
                    )";
                    await conn.OpenAsync();
                    using var cmd3 = new SqlCommand(query3, conn);
                    cmd3.Parameters.AddWithValue("@userId", userId);
                    cmd3.Parameters.AddWithValue("@rollNumber", command.rollNumber);
                    //using var reader = await cmd.ExecuteReaderAsync();
                    int isDataCount = await cmd3.ExecuteNonQueryAsync();
                    if (isDataCount > 0)
                    {
                        conn.Close();
                        return Ok(new { success = true, data = "", errorMessage = "" });
                    }
                    conn.Close();
                    //int isDataCount = await cmd1.ExecuteNonQueryAsync();

                }

                //Dictionary<string, string> sqlParameter = new Dictionary<string, string>();
                //sqlParameter.Add("democ", command.email);
                //string query = "insert into Users (collegeid,role,firstname,lastname,dbo,gender,phonenumber,rollnumber,course,semester,email,passwordhash,CreatedAt) " +
                //    "values ('"+ command.collegeId 
                //    + "','Student','" + command.firstName
                //    + "','"+command.lastName
                //    + "','"+command.dob
                //    + "','"+command.gender
                //    + "','"+command.phone
                //    + "','"+command.rollNumber
                //    + "','"+command.course
                //    + "','"+command.semester
                //    + "','"+command.email
                //    + "','"+ hashedPassword
                //    + "',getdate())";


                //conn.Open();
                //using var cmd = new SqlCommand(query, conn);

                //int isDataCount = await cmd.ExecuteNonQueryAsync();

                //if(isDataCount > 0)
                //{
                //    conn.Close();
                //    return Ok(new { success = true, data = "", errorMessage="" });
                //}

                //var result = await _mediator.Send(command);
                //return result.Success ? Ok(result) : BadRequest(result);
            }
            catch (Exception ex)
            {
                conn.Close();
                return Ok(new { success = false, data = "", errorMessage = ex.Message });
            }
            finally
            {
                conn.Close();
            }
            return Ok(new { success = false, data = "", errorMessage = "" });
        }

        // POST /api/auth/register/teacher
        [AllowAnonymous] // opt one action back out if needed
        [HttpPost("register/teacher")]
        public async Task<IActionResult> RegisterTeacher([FromBody] RegisterTeacherCommand command)
        {
            var connectionString = _configuration["ConnectionStrings:ApplicationString"];
            var college = new List<object>();
            using var conn = new SqlConnection(connectionString);
            try
            {
                //conn.Open();
                ////use for check email allready use or not
                //string emailquery = "select * from users where email ='" + command.email + "'";
                //using var cmd1 = new SqlCommand(emailquery, conn);
                //var reader = await cmd1.ExecuteReaderAsync();
                ////int ismailContain = await cmd1.ExecuteReaderAsync();
                //if (reader.Read())
                //{
                //    conn.Close();
                //    return Ok(new { success = false, data = "", errorMessage = "Email allready register." });
                //}
                //conn.Close();

                await conn.OpenAsync();

                const string query = @"select * from users where email =  @Email ";

                using var cmd = new SqlCommand(query, conn);
                cmd.Parameters.AddWithValue("@Email", command.email);

                using var reader = await cmd.ExecuteReaderAsync();

                if (await reader.ReadAsync())
                {
                    conn.Close();
                    return Ok(new { success = false, data = "", errorMessage = "Email allready register." });
                }
                conn.Close();
                // During registration
                var hasher = new PasswordHasher();
                string hashedPassword = hasher.HashPassword(command.password);
                // Store hashedPassword in Users.PasswordHash column

                //Dictionary<string, string> sqlParameter = new Dictionary<string, string>();
                //sqlParameter.Add("democ", command.email);
                string query1 = @"insert into Users (collegeid,role,firstname,lastname,Department,Email,EmployeeCode,PasswordHash,PhoneNumber,CreatedAt) " +
                    "values (@collegeId,'Teacher',@firstName ,@lastName ,@department,@email,@employeeCode,@hashedPasswordSave,@teacherPhone,@CurrentDate)";

                var query2 = @"
                    INSERT INTO Users
                    (
                        collegeid,
                        role,
                        firstname,
                        lastname,
                        Department,
                        Email,
                        EmployeeCode,
                        PasswordHash,
                        PhoneNumber,
                        CreatedAt
                    )
                    OUTPUT INSERTED.userid
                    VALUES
                    (
                        @collegeId,
                        'Teacher',
                        @firstName,
                        @lastName,
                        @department,
                        @email,
                        @employeeCode,
                        @hashedPasswordSave,
                        @teacherPhone,
                        @CurrentDate
                    )";

                //conn.Open();
                await conn.OpenAsync();
                using var cmd1 = new SqlCommand(query2, conn);

                cmd1.Parameters.AddWithValue("@collegeId", command.collegeId);
                cmd1.Parameters.AddWithValue("@firstName", command.firstName);
                cmd1.Parameters.AddWithValue("@lastName", command.lastName);
                cmd1.Parameters.AddWithValue("@department", command.department);
                cmd1.Parameters.AddWithValue("@email", command.email);
                cmd1.Parameters.AddWithValue("@employeeCode", command.employeeCode);
                cmd1.Parameters.AddWithValue("@hashedPasswordSave", hashedPassword);
                cmd1.Parameters.AddWithValue("@teacherPhone", command.teacherPhone);
                cmd1.Parameters.AddWithValue("@CurrentDate", DateTime.Now);

                //using var reader = await cmd.ExecuteReaderAsync();

                //int isDataCount = await cmd1.ExecuteNonQueryAsync();

                int userId = Convert.ToInt32(await cmd1.ExecuteScalarAsync());
                conn.Close();
                if (userId != 0)
                {
                    var query3 = @"
                    INSERT INTO TeacherProfiles
                    (
                        UserId,
                        Department,
                        EmployeeCode
                    )
                    VALUES
                    (
                        @userId,
                        @department,
                        @EmployeeCode
                    )";
                    await conn.OpenAsync();
                    using var cmd2 = new SqlCommand(query3, conn);
                    cmd2.Parameters.AddWithValue("@userId", userId);
                    cmd2.Parameters.AddWithValue("@department", command.department);
                    cmd2.Parameters.AddWithValue("@EmployeeCode", command.employeeCode);
                    //using var reader = await cmd.ExecuteReaderAsync();
                    int isDataCount = await cmd2.ExecuteNonQueryAsync();
                    if (isDataCount > 0)
                    {
                        conn.Close();
                        return Ok(new { success = true, data = "", errorMessage = "" });
                    }
                    conn.Close();
                    //int isDataCount = await cmd1.ExecuteNonQueryAsync();

                }


               

                //var result = await _mediator.Send(command);
                //return result.Success ? Ok(result) : BadRequest(result);
            }
            catch (Exception ex)
            {
                conn.Close();
                return Ok(new { success = false, data = "", errorMessage = ex.Message });
            }
            finally
            {
                conn.Close();
            }
            return Ok(new { success = false, data = "", errorMessage = "" });
        }

        // POST /api/auth/login
        //[HttpPost("login")]
        //public async Task<IActionResult> Login([FromBody] LoginCommand command)
        //{
        //    var result = await _mediator.Send(command);
        //    //return result.Success ? Ok(result) : Unauthorized(result);
        //    return Ok(new { message = "Login endpoint call Successfully." });
        //}


        // POST /api/auth/login
        //[HttpPost("login")]
        //public async Task<IActionResult> Login([FromBody] LoginCommand command)
        //{
        //    var connectionString = _configuration["ConnectionStrings:ApplicationString"];
        //    var data = new List<object>();
        //    SqlConnection conn = new SqlConnection(connectionString);
        //    bool islogin = false;
        //    try
        //    {
        //        conn.Open();
        //        //use for check email allready use or not
        //        //string emailquery = "select * from users where email ='" + command.Email + "' and PasswordHash = '" + command.Password + "'";
        //        string emailquery = "select userid,email,role=CASE WHEN role ='SuperAdmin' and CollegeId is null THEN '/SuperAdminDashboardDemo' WHEN ROLE = 'CollegeAdmin' and collegeid is not null THEN '/CollegeAdminDashboardDemo' WHEN ROLE = 'Teacher' and collegeid is not null THEN 'Teacher/Dashbord' WHEN ROLE = 'Student' and collegeid is not null THEN 'Student/Dashbord' ELSE '' END from users where email = '" + command.Email+"' and PasswordHash = '"+command.Password+"'";
        //        using var cmd1 = new SqlCommand(emailquery, conn);
        //        var reader = await cmd1.ExecuteReaderAsync();
        //        //int ismailContain = await cmd1.ExecuteReaderAsync();
        //        //if (reader.Read())
        //        //{
        //        //    conn.Close();
        //        //    return Ok(new { success = true, data = "", errorMessage = "" });
        //        //}

        //        while (await reader.ReadAsync())
        //        {
        //            islogin = true;
        //            data.Add(new
        //            {
        //                id = reader["userid"],
        //                name = reader["email"],
        //                navigate = reader["role"]
        //            });
        //        }
        //        return Ok(new { success = islogin, data = data, errorMessage = "" });

        //        conn.Close();
        //    }
        //    catch (Exception ex)
        //    {
        //        conn.Close();
        //        return Ok(new { success = islogin, data = "", errorMessage = ex.Message });
        //    }
        //    finally
        //    {
        //        conn.Close();
        //    }
        //    return Ok(new { success = islogin, data = "", errorMessage = "" });
        //}


        [AllowAnonymous] // opt one action back out if needed
        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] LoginRequest request)
        {
            try
            {
                var user = await _userRepository.GetByEmailAsync(request.Email);

                if (user is not null && user.PasswordHash == null)
                    return Ok(new { success = false, errorMessage = "ForgotPassword" });


                if (user is null || !BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
                {
                    await _audit.LogAsync("Login Failed", $"Invalid email or password attempt for {request.Email}", "FailedLogin");
                    return Ok(new { success = false, errorMessage = "Invalid email or password" });
                }

                if (user.Status != "Active")
                {
                    await _audit.LogAsync("Login Blocked (Inactive)", $"Inactive account login attempt for {request.Email} (Status: {user.Status})", "FailedLogin");
                    return Ok(new { success = false, errorMessage = "Accountnotactive" });
                }


                var accessToken = _jwtService.GenerateAccessToken(
                    user.Id, user.Email, user.Role, user.CollegeId, user.FullName);


                //========================================================

                if (request.deviceId == null || request.deviceId == "")
                {
                    return Ok(new LoginResponse
                    {
                        success = false,
                        errorMessage = "DeviceId is null. Please try after some time.",
                        AccessToken = "",
                        RefreshToken = "",
                        Role = user.Role,
                        FullName = user.FullName
                    });
                }

                // new code with device id
                //var activeSessions = await _refreshTokenRepository.GetActiveByUserIdAsync(user.Id);
                //bool isDeviceActive = Convert.ToBoolean(_refreshTokenRepository.CheckDeviceActiveOrNotByUserIdAsync(user.Id, request.deviceId, request.deviceName));
                var isDeviceActive = await _refreshTokenRepository.CheckDeviceActiveOrNotByUserIdAsync(user.Id, request.deviceId, request.deviceName);

                

                //await _refreshTokenRepository.GetActiveUserByUserIdAsync(user.Id);
                // "active" = IsRevoked = 0 AND ExpiresAt > now

                if (isDeviceActive)
                {
                    // re-login on a device already recognized as theirs — just rotate it, no limit check needed
                    //await _refreshTokenRepo.RevokeAsync(sameDeviceSession.Id);
                    //return Result<LoginResponse>.Ok(await IssueTokens(user, cmd.DeviceId, cmd.DeviceName));
                    await _refreshTokenRepository.RevokeByUserIdAndDeviceIDAsync(user.Id, request.deviceId);
                    var refreshTokenv1 = _jwtService.GenerateRefreshToken();

             

                    await _refreshTokenRepository.StoreAsync(
                        user.Id,
                        refreshTokenv1,
                        DateTime.UtcNow.AddDays(_jwtSettings.RefreshTokenExpiryDays),
                        request.deviceId, 
                        request.deviceName);

                    await _audit.LogAsync("User Login", $"{user.Email} ({user.Role}) re-authenticated on {request.deviceName}", "Login");

                    return Ok(new LoginResponse
                    {
                        success = true,
                        AccessToken = accessToken,
                        RefreshToken = refreshTokenv1,
                        Role = user.Role,
                        FullName = user.FullName
                    });
                }

                
                var activeSessions = await _refreshTokenRepository.GetActiveUserByUserIdAsync(user.Id);
                // "active" = IsRevoked = 0 AND ExpiresAt > now


                if (activeSessions.ActiveUserList.Count >= user.MaxConcurrentDevices)
                {
                    await _audit.LogAsync("Device Limit Reached", $"{user.Email} hit max device limit ({user.MaxConcurrentDevices}) from {request.deviceName}", "Security");
                    return Ok(new LoginResponse
                    {
                        success = false,
                        errorMessage = "DEVICE_LIMIT_REACHED",
                        AccessToken = "",
                        RefreshToken = "",
                        Role = user.Role,
                        FullName = user.FullName,
                        Data = System.Text.Json.JsonSerializer.Serialize(activeSessions.ActiveUserList)
                    });
                }
                // end code

                //====================================================================


                // revoke/ delete old refresh token before new one is created
                //await _refreshTokenRepository.RevokeByUserIdAsync(user.Id);

                var refreshToken = _jwtService.GenerateRefreshToken();

                await _refreshTokenRepository.StoreAsync(
                    user.Id,
                    refreshToken,
                    DateTime.UtcNow.AddDays(_jwtSettings.RefreshTokenExpiryDays),
                    request.deviceId, 
                    request.deviceName);

                await _audit.LogAsync("User Login", $"{user.Email} ({user.Role}) signed in from {request.deviceName}", "Login");

                return Ok(new LoginResponse
                {
                    success = true,
                    AccessToken = accessToken,
                    RefreshToken = refreshToken,
                    Role = user.Role,
                    FullName = user.FullName
                });
            }
            catch(Exception ex)
            {
                await _audit.LogAsync("Login Error", $"Exception during login for {request.Email}: {ex.Message}", "Critical");
                return Ok(new 
                {
                    success = false,
                    errorMessage = ex.Message,

                });
            }
            
        }

        [AllowAnonymous] // opt one action back out if needed
        [HttpPost("LogOutActiveAccout")]
        public async Task<IActionResult> LogOutActiveAccout([FromBody] LoginRequest request)
        {
            try
            {
                var user = await _userRepository.GetByEmailAsync(request.Email);

                if (user is null || !BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
                    return Unauthorized(new { success = false, errorMessage = "Invalid email or password" });

                await _refreshTokenRepository.RevokeByUserIdAndDeviceIDAsync(user.Id, request.deviceId);

                string demoid = Convert.ToString(user.Id);

                //await OnlineExaminationSystemAPI.Controllers.NotificationController.SendNotificationToSpecificUser(demoid, "");

                //var notificationController = (NotificationController)HttpContext.RequestServices.GetService(typeof(NotificationController));
                //if (notificationController != null)
                //{
                //    await notificationController.SendNotificationToSpecificUser(demoid, "");
                //}


                NotificationController _NotificationController = new NotificationController(_hub);

                string logoutmessage = "Account LogOut by " + user.FullName;

                await _NotificationController.LogoutNotificationToSpecificUser(demoid, logoutmessage);
                await _audit.LogAsync("Force Device Logout", $"{request.Email} forced logout of device {request.deviceId}", "Security");

                return Ok(new LoginResponse
                {
                    success = true
                });

            }
            catch(Exception ex)
            {
                await _audit.LogAsync("Login Error", $"Exception during login for {request.Email}: {ex.Message}", "Critical");
                return Ok(new 
                {
                    success = false,
                    errorMessage = ex.Message,

                });
            }
            
        }



        [HttpPost("refresh-access")]
        public async Task<IActionResult> Refresh([FromBody] RefreshRequest request)
        {

            try
            {

                var storedToken = await _refreshTokenRepository.GetValidTokenAsync(request.RefreshToken);

                if (storedToken is null)
                    return Unauthorized(new { success = false, errorMessage = "Invalid or expired refresh token", navigate = "/login" });

                if (storedToken.IsRevoked || storedToken.ExpiresAt < DateTime.UtcNow)
                    return Unauthorized(new { success = false, errorMessage = "Invalid or expired refresh token", navigate = "/login" });

                var user = await _userRepository.GetByIdAsync(storedToken.UserId);
                if (user is null)
                    return Unauthorized(new { success = false, errorMessage = "User no longer exists", navigate = "/login" });

                if(request.deviceId == null || request.deviceId == "")
                {
                    return Ok(new { success = false, errorMessage = "Something went wrong. Please try after some time", navigate = "/login" });
                }

                // Rotate: revoke the old refresh token before issuing a new one
                await _refreshTokenRepository.RevokeAsync(request.RefreshToken);

                var newAccessToken = _jwtService.GenerateAccessToken(
                    user.Id, user.Email, user.Role, user.CollegeId, user.FullName);

                var newRefreshToken = _jwtService.GenerateRefreshToken();

                await _refreshTokenRepository.StoreAsync(
                    user.Id,
                    newRefreshToken,
                    DateTime.UtcNow.AddDays(_jwtSettings.RefreshTokenExpiryDays),
                    request.deviceId,
                    request.deviceName);

                return Ok(new LoginResponse
                {
                    success = true,
                    AccessToken = newAccessToken,
                    RefreshToken = newRefreshToken,
                    Role = user.Role,
                    FullName = user.FullName
                });
            }
            catch(Exception ex)
            {
                return Ok(new { success = false, errorMessage = "Invalid or expired refresh token", navigate = "/login" });
            }

        }


        [HttpPost("logout")]
        [Authorize]
        public async Task<IActionResult> Logout([FromBody] RefreshRequestDataForLogout request)
        {
            try 
            {
            //    await _refreshTokenRepository.RevokeAsync(request.RefreshToken);
            //    return Ok(new { success = true, data = "Logged out", navigate = "/login" });


                // 1. Get data from the access token (already validated by [Authorize])
                var userId = User.FindFirst("sub")?.Value
                          ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                var jti = User.FindFirst(JwtRegisteredClaimNames.Jti)?.Value;

                if (userId is null) return Ok(new { success = false, data = "LogoutFail", navigate = "" });

                // 2. Revoke refresh token(s)
                //await _authService.RevokeRefreshTokensAsync(userId, request?.RefreshToken);
                await _refreshTokenRepository.RevokeAsync(request.RefreshToken);
                var emailClaim = User.FindFirstValue(ClaimTypes.Email) ?? User.FindFirst("email")?.Value ?? $"User #{userId}";
                await _audit.LogAsync("User Logout", $"{emailClaim} signed out", "Logout");

                // 3. (Optional) blacklist the access token until it expires
                var exp = User.FindFirst(JwtRegisteredClaimNames.Exp)?.Value;

                return Ok(new { success = true, data = "Logged out", navigate = "/login" });

            }
            catch(Exception ex)
            {
                return Ok(new { success = false, errorMessage = ex.Message , navigate = "/login" });
            }
            
        }


        //public bool CheckDeviceActiveOrNotByUserIdAsync(int UserId, string deviceId, string deviceName)
        //{
        //    try
        //    {
        //        int useridvalue = Convert.ToInt32(UserId);

        //        bool rowvalue = false;
        //        using var conn = new SqlConnection(_connectionString);
        //        conn.OpenAsync();

        //        const string query = "select * from RefreshTokens where IsRevoked = 0 and UserId = @UserId and ExpiresAt > @CurrentDateTime and DeviceId = @DeviceId";

        //        using var cmd = new SqlCommand(query, conn);
        //        cmd.Parameters.AddWithValue("@UserId", useridvalue);
        //        cmd.Parameters.AddWithValue("@DeviceId", deviceId);
        //        cmd.Parameters.AddWithValue("@CurrentDateTime", DateTime.UtcNow);


        //        using var reader = cmd.ExecuteReader();

        //        if (reader.Read())
        //        {
        //            return true;
        //        }
        //        else
        //        {
        //            return false;
        //        }
        //    }
        //    catch (Exception ex)
        //    {
        //        //throw ex;
        //        return false;
        //    }


        //}


        [Authorize]
        [HttpPost("verify-reset-code")]
        public async Task<IActionResult> OTPVerify([FromBody] Forgotpasswordmailsend Forgotpasswordmailsend)
        {

            try
            {
                var user = await _userRepository.GetByEmailAsync(Forgotpasswordmailsend.Email);

                if (user is null)
                    return Unauthorized(new { success = false, errorMessage = "Invalid email" });

                if (user.Status != "Active")
                    return Unauthorized(new { success = false, errorMessage = "Account is not active yet" });

                string otp = Forgotpasswordmailsend.code;

                bool isVerifyotp = await _refreshTokenRepository.Verifyintodb(user.Id, otp);

                if (!isVerifyotp)
                {
                    return Ok(new { success = false, errorMessage = "Something went wrong. Please try after some time." });
                }
              

                var accessToken = _jwtService.GenerateAccessToken(
                        user.Id, user.Email, user.Role, user.CollegeId, user.FullName);

                await _audit.LogAsync("Password Reset Code Verified", $"{user.Email} verified their password reset OTP", "Security");

                return Ok(new LoginResponse
                {
                    success = true,
                    AccessToken = "",
                    RefreshToken = "",
                    Role = "",
                    FullName = ""
                });
            }
            catch (Exception ex)
            {
                return Ok(new
                {
                    success = false,
                    errorMessage = ex.Message,

                });
            }

        }
        [AllowAnonymous]
        [HttpPost("forgot-password")]
        public async Task<IActionResult> ForgotPassword([FromBody] Forgotpasswordmailsend Forgotpasswordmailsend)
        {

            try
            {
                var user = await _userRepository.GetByEmailAsync(Forgotpasswordmailsend.Email);

                if (user is null)
                    return Ok(new { success = true, message = "If an account with that email exists, an OTP has been sent." });

                if (user.Status != "Active")
                    return Unauthorized(new { success = false, errorMessage = "Account is not active yet" });

                string otp = Random.Shared.Next(100000, 1000000).ToString();

                bool isotpsave = await _refreshTokenRepository.Createorsaveotpintodb(user.Id, otp);

                if (isotpsave)
                {


                    string htmlBody = $@"
<!DOCTYPE html>
<html>
<head>
    <meta charset='UTF-8'>
    <meta name='viewport' content='width=device-width, initial-scale=1.0'>
    <title>OTP Verification</title>
</head>

<body style='margin:0; padding:0; background:#f5f5f5; font-family:Arial, sans-serif;'>

    <div style='max-width:500px; margin:40px auto; background:#ffffff; padding:30px; text-align:center; border-radius:8px;'>

        <h2 style='color:#f97316; margin-bottom:10px;'>
            OTP Verification
        </h2>

        <p style='color:#555; font-size:15px;'>
            Your verification code is:
        </p>

        <div style='
            display:inline-block;
            background:#fff7ed;
            color:#f97316;
            font-size:30px;
            font-weight:bold;
            letter-spacing:6px;
            padding:12px 25px;
            margin:15px 0;
            border-radius:6px;
        '>
            {otp}
        </div>

        <p style='color:#777; font-size:14px;'>
            This OTP is valid for <strong>10 minutes</strong>.
        </p>

        <p style='color:#999; font-size:12px; margin-top:25px;'>
            If you didn't request this OTP, please ignore this email.
        </p>

    </div>

</body>
</html>";

                    // send email with otp


                    string Emailsubject = "Your OTP Verification Code";

                    await _emailService.SendEmailAsync(Forgotpasswordmailsend.Email, htmlBody, Emailsubject);
                }
                else
                {
                    return Ok(new { success = false, errorMessage = "Something went wrong. Please try after some time." });
                }

                var accessToken = _jwtService.GenerateAccessToken(
                    user.Id, user.Email, user.Role, user.CollegeId, user.FullName);

                await _audit.LogAsync("Password Reset Requested", $"OTP sent for password reset to {user.Email}", "Security");

                return Ok(new LoginResponse
                {
                    success = true,
                    AccessToken = accessToken,
                    RefreshToken = "",
                    Role = "",
                    FullName = ""
                });
            }
            catch (Exception ex)
            {
                return Ok(new
                {
                    success = false,
                    errorMessage = ex.Message,

                });
            }

        }


        [Authorize]
        [HttpPost("reset-password")]
        public async Task<IActionResult> resetpassword([FromBody] Forgotpasswordmailsend Forgotpasswordmailsend)
        {

            try
            {
                var user = await _userRepository.GetByEmailAsync(Forgotpasswordmailsend.Email);

                if (user is null)
                    return Unauthorized(new { success = false, errorMessage = "Invalid email" });

                if (user.Status != "Active")
                    return Unauthorized(new { success = false, errorMessage = "Account is not active yet" });

                string newPassword = Forgotpasswordmailsend.newPassword;

                bool isResetNewPassword = await _refreshTokenRepository.ResetUpdatepassword(user.Id, newPassword);

                if (!isResetNewPassword)
                {
                    return Ok(new { success = false, errorMessage = "Something went wrong. Please try after some time." });
                }


                var accessToken = _jwtService.GenerateAccessToken(
                        user.Id, user.Email, user.Role, user.CollegeId, user.FullName);

                await _audit.LogAsync("Password Reset Completed", $"{user.Email} reset their password", "Security");

                return Ok(new LoginResponse
                {
                    success = true,
                    AccessToken = "",
                    RefreshToken = "",
                    Role = "",
                    FullName = ""
                });
            }
            catch (Exception ex)
            {
                return Ok(new
                {
                    success = false,
                    errorMessage = ex.Message,

                });
            }

        }

    }
}
