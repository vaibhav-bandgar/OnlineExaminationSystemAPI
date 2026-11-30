//namespace OnlineExaminationSystem.Server.Model.Auth.Dtos
//{
//    public class AuthResponseDto
//    {
//    }
//}

namespace OnlineExaminationSystem.Server.Model.Auth.Dtos;

// Shape returned to the frontend after successful register/login
public class AuthResponseDto
{
    public int UserId { get; set; }
    public string FirstName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string? AccessToken { get; set; } // null for register (Pending), set for login
}