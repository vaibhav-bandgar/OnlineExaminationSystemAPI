using OnlineExaminationSystem.Server.Model.Enums;

namespace OnlineExaminationSystem.Server.Model.Entities
{
    public class User
    {
        public int UserId { get; set; }
        public int? CollegeId { get; set; }
        public UserRole Role { get; set; }
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string? PasswordHash { get; set; }
        public UserStatus Status { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}
