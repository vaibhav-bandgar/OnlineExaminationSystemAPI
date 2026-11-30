namespace OnlineExaminationSystemAPI.Model.Auth.Dtos
{
    public class UserDto
    {
        public int Id { get; set; }
        public string Email { get; set; }
        public string? PasswordHash { get; set; }
        public string Role { get; set; }
        public int CollegeId { get; set; }
        public string FullName { get; set; }
        public string Status { get; set; }
        public int MaxConcurrentDevices { get; set; }
    }
}
