namespace OnlineExaminationSystemAPI.Model.SuperAdmin
{

    public class SuperAdminDashboardDto
    {
        public SuperAdminStatsDto Stats { get; set; } = new();
        //public SuperAdminInfoDto SupInfo { get; set; } = new();
        public List<PendingCollegeDto> colleges { get; set; } = new();
        public List<RecentActivityDto> activity { get; set; } = new();
        public List<SuperAdminInfoDto> SupInfo { get; set; } = new();
        public string adminName { get; set; }
        public string adminInitials { get; set; }
    }

    public class SuperAdminStatsDto
    {
        public int TotalColleges { get; set; }
        public int ActiveColleges { get; set; }
        public int PendingCollegeApprovals { get; set; }
        public int TotalUsers { get; set; }
        public int TotalTeachers { get; set; }
        public int TotalStudents { get; set; }
        public int TotalCollegeAdmin { get; set; }
    }

    public class PendingCollegeDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string AdminEmail { get; set; } = string.Empty;
        public string location { get; set; } = string.Empty;
        public int userCount { get; set; } = 0 ;
        public string status { get; set; } = string.Empty;
        public DateTime RegisteredAt { get; set; }
    }

    public class RecentActivityDto
    {
        public int id { get; set; }
        public string text { get; set; } = string.Empty;
        public string iconColor { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty;
        public string boldText { get; set; } = string.Empty;
        public DateTime timeLabel { get; set; }
    }
    public class SuperAdminInfoDto
    {
        public string Name { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        public string adminInitials { get; set; } = string.Empty;
    }

}
