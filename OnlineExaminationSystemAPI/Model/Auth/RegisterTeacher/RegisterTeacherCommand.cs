namespace OnlineExaminationSystem.Server.Model.Auth.RegisterTeacher
{
    public record RegisterTeacherCommand
    (
        int collegeId,
        string department,
        string email,
        string employeeCode,
        string firstName,
        string lastName,
        string password,
        string teacherPhone
    );
}
