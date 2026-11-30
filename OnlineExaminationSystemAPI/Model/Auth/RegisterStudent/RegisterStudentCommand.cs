namespace OnlineExaminationSystem.Server.Model.Auth.RegisterStudent
{
    public record RegisterStudentCommand
    (
        // This mirrors exactly what RegisterPage.tsx sends for role = "Student"
        //public record RegisterStudentCommand(
            int collegeId,
            string firstName,
            string lastName,
            string dob,
            string gender,
            string email,
            string phone,
            string rollNumber,
            string course,
            string semester,
            string password
    //) 
    );
}
