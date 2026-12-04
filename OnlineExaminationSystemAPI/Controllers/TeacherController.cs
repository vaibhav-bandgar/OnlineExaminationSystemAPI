using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using OnlineExaminationSystemAPI.Services;
using System.Security.Claims;

namespace OnlineExaminationSystemAPI.Controllers
{
    [ApiController]
    [Route("api/teacher")]
    [Authorize]
    public class TeacherController : ControllerBase
    {
        private readonly IConfiguration _configuration;
        private readonly IAuditLogService _audit;

        public TeacherController(IConfiguration configuration, IAuditLogService audit)
        {
            _configuration = configuration;
            _audit = audit;
        }

        private string ConnStr => _configuration["ConnectionStrings:ApplicationString"]!;

        private int GetCollegeId() => int.TryParse(User.FindFirstValue("collegeId"), out var id) ? id : 0;
        private int GetUserId()
        {
            var raw = User.FindFirstValue(ClaimTypes.NameIdentifier)
                   ?? User.FindFirstValue(System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.Sub);
            return int.TryParse(raw, out var id) ? id : 0;
        }

        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        // GET /api/teacher/dashboard
        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        [HttpGet("dashboard")]
        public async Task<IActionResult> GetDashboard()
        {
            var collegeId = GetCollegeId();
            var userId = GetUserId();
            if (collegeId == 0 || userId == 0) return Unauthorized();

            await using var conn = new SqlConnection(ConnStr);
            await conn.OpenAsync();

            int totalQuestions = 0, totalExams = 0, publishedExams = 0, totalSubmissions = 0;
            const string kpiSql = @"
                SELECT
                    (SELECT COUNT(*) FROM Questions WHERE CollegeId=@cid AND IsDeleted=0) AS TotalQuestions,
                    (SELECT COUNT(*) FROM Exams WHERE CollegeId=@cid AND IsDeleted=0) AS TotalExams,
                    (SELECT COUNT(*) FROM Exams WHERE CollegeId=@cid AND Status='Published' AND IsDeleted=0) AS PublishedExams,
                    (SELECT COUNT(*) FROM ExamAttempts WHERE CollegeId=@cid AND Status IN ('Submitted','AutoSubmitted')) AS TotalSubmissions";

            await using (var cmd = new SqlCommand(kpiSql, conn))
            {
                cmd.Parameters.AddWithValue("@cid", collegeId);
                await using var r = await cmd.ExecuteReaderAsync();
                if (await r.ReadAsync())
                {
                    totalQuestions = r.GetInt32(0);
                    totalExams = r.GetInt32(1);
                    publishedExams = r.GetInt32(2);
                    totalSubmissions = r.GetInt32(3);
                }
            }

            string teacherName = "Teacher";
            await using (var cmd = new SqlCommand("SELECT FirstName + ' ' + LastName FROM Users WHERE UserId=@uid", conn))
            {
                cmd.Parameters.AddWithValue("@uid", userId);
                teacherName = (await cmd.ExecuteScalarAsync())?.ToString() ?? "Teacher";
            }

            var recentExams = new List<object>();
            const string examSql = @"
                SELECT TOP 5 e.ExamId, e.Title, e.Subject, e.DurationMinutes, e.TotalMarks, e.Status, e.CreatedAt,
                       (SELECT COUNT(*) FROM ExamQuestions eq WHERE eq.ExamId=e.ExamId) AS QuestionCount,
                       (SELECT COUNT(*) FROM ExamAttempts ea WHERE ea.ExamId=e.ExamId AND ea.Status IN ('Submitted','AutoSubmitted')) AS AttemptCount
                FROM Exams e
                WHERE e.CollegeId=@cid AND e.IsDeleted=0
                ORDER BY e.CreatedAt DESC";

            await using (var cmd = new SqlCommand(examSql, conn))
            {
                cmd.Parameters.AddWithValue("@cid", collegeId);
                await using var r = await cmd.ExecuteReaderAsync();
                while (await r.ReadAsync())
                {
                    recentExams.Add(new
                    {
                        examId = r.GetInt32(0),
                        title = r["Title"].ToString()!,
                        subject = r["Subject"].ToString()!,
                        durationMinutes = r.GetInt32(r.GetOrdinal("DurationMinutes")),
                        totalMarks = r.GetInt32(r.GetOrdinal("TotalMarks")),
                        status = r["Status"].ToString()!,
                        questionCount = r.GetInt32(r.GetOrdinal("QuestionCount")),
                        attemptCount = r.GetInt32(r.GetOrdinal("AttemptCount")),
                        createdAt = r.GetDateTime(r.GetOrdinal("CreatedAt"))
                    });
                }
            }

            return Ok(new
            {
                teacherName,
                stats = new[]
                {
                    new { icon="❓", iconColor="blue",   value=totalQuestions,   label="Question Bank" },
                    new { icon="📝", iconColor="orange", value=totalExams,       label="Total Exams" },
                    new { icon="🚀", iconColor="green",  value=publishedExams,   label="Published Exams" },
                    new { icon="📊", iconColor="purple", value=totalSubmissions, label="Submissions" },
                },
                recentExams
            });
        }

        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        // GET /api/teacher/questions
        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        [HttpGet("questions")]
        public async Task<IActionResult> GetQuestions(
            [FromQuery] string? subject = null,
            [FromQuery] string? difficulty = null,
            [FromQuery] string? search = null)
        {
            var collegeId = GetCollegeId();
            if (collegeId == 0) return Unauthorized();

            await using var conn = new SqlConnection(ConnStr);
            await conn.OpenAsync();

            var where = new List<string> { "CollegeId=@cid", "IsDeleted=0" };
            if (!string.IsNullOrWhiteSpace(subject) && subject != "All") where.Add("Subject=@subj");
            if (!string.IsNullOrWhiteSpace(difficulty) && difficulty != "All") where.Add("Difficulty=@diff");
            if (!string.IsNullOrWhiteSpace(search)) where.Add("(QuestionText LIKE @srch OR Subject LIKE @srch OR Topic LIKE @srch)");

            var sql = $@"
                SELECT QuestionId, Subject, Topic, Difficulty, QuestionType, QuestionText,
                       OptionA, OptionB, OptionC, OptionD, CorrectOption, Marks, Explanation, CreatedAt
                FROM Questions
                WHERE {string.Join(" AND ", where)}
                ORDER BY CreatedAt DESC";

            var questions = new List<object>();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@cid", collegeId);
            if (!string.IsNullOrWhiteSpace(subject) && subject != "All") cmd.Parameters.AddWithValue("@subj", subject);
            if (!string.IsNullOrWhiteSpace(difficulty) && difficulty != "All") cmd.Parameters.AddWithValue("@diff", difficulty);
            if (!string.IsNullOrWhiteSpace(search)) cmd.Parameters.AddWithValue("@srch", $"%{search}%");

            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                questions.Add(new
                {
                    questionId = r.GetInt32(0),
                    subject = r["Subject"].ToString()!,
                    topic = r["Topic"]?.ToString() ?? "",
                    difficulty = r["Difficulty"].ToString()!,
                    questionType = r["QuestionType"].ToString()!,
                    questionText = r["QuestionText"].ToString()!,
                    optionA = r["OptionA"].ToString()!,
                    optionB = r["OptionB"].ToString()!,
                    optionC = r["OptionC"]?.ToString() ?? "",
                    optionD = r["OptionD"]?.ToString() ?? "",
                    correctOption = r["CorrectOption"].ToString()!.Trim(),
                    marks = r.GetInt32(r.GetOrdinal("Marks")),
                    explanation = r["Explanation"]?.ToString() ?? "",
                    createdAt = r.GetDateTime(r.GetOrdinal("CreatedAt"))
                });
            }

            return Ok(new { questions });
        }

        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        // POST /api/teacher/questions
        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        [HttpPost("questions")]
        public async Task<IActionResult> CreateQuestion([FromBody] CreateQuestionRequest req)
        {
            var collegeId = GetCollegeId();
            var userId = GetUserId();
            if (collegeId == 0 || userId == 0) return Unauthorized();
            if (string.IsNullOrWhiteSpace(req.Subject) || string.IsNullOrWhiteSpace(req.QuestionText) ||
                string.IsNullOrWhiteSpace(req.OptionA) || string.IsNullOrWhiteSpace(req.OptionB))
                return BadRequest(new { message = "Subject, question text, and at least Options A & B are required." });

            var correct = (req.CorrectOption ?? "A").Trim().ToUpperInvariant();
            if (correct is not ("A" or "B" or "C" or "D"))
                return BadRequest(new { message = "CorrectOption must be A, B, C, or D." });

            await using var conn = new SqlConnection(ConnStr);
            await conn.OpenAsync();

            const string sql = @"
                INSERT INTO Questions (CollegeId, CreatedByUserId, Subject, Topic, Difficulty, QuestionType,
                                       QuestionText, OptionA, OptionB, OptionC, OptionD, CorrectOption, Marks, Explanation)
                OUTPUT INSERTED.QuestionId
                VALUES (@cid, @uid, @subj, @topic, @diff, @qtype, @qtext, @a, @b, @c, @d, @ans, @marks, @exp)";

            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@cid", collegeId);
            cmd.Parameters.AddWithValue("@uid", userId);
            cmd.Parameters.AddWithValue("@subj", req.Subject.Trim());
            cmd.Parameters.AddWithValue("@topic", (req.Topic ?? "").Trim());
            cmd.Parameters.AddWithValue("@diff", string.IsNullOrWhiteSpace(req.Difficulty) ? "Medium" : req.Difficulty.Trim());
            cmd.Parameters.AddWithValue("@qtype", string.IsNullOrWhiteSpace(req.QuestionType) ? "MCQ" : req.QuestionType.Trim());
            cmd.Parameters.AddWithValue("@qtext", req.QuestionText.Trim());
            cmd.Parameters.AddWithValue("@a", req.OptionA.Trim());
            cmd.Parameters.AddWithValue("@b", req.OptionB.Trim());
            cmd.Parameters.AddWithValue("@c", (req.OptionC ?? "").Trim());
            cmd.Parameters.AddWithValue("@d", (req.OptionD ?? "").Trim());
            cmd.Parameters.AddWithValue("@ans", correct);
            cmd.Parameters.AddWithValue("@marks", req.Marks > 0 ? req.Marks : 1);
            cmd.Parameters.AddWithValue("@exp", (req.Explanation ?? "").Trim());

            var questionId = (int)(await cmd.ExecuteScalarAsync())!;
            await _audit.LogAsync("Teacher Question Bank", $"Created question #{questionId} ({req.Subject.Trim()}) CollegeId={collegeId}", "Success");

            return Ok(new { questionId, message = "Question added to bank." });
        }

        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        // POST /api/teacher/questions/bulk
        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        [HttpPost("questions/bulk")]
        public async Task<IActionResult> BulkCreateQuestions([FromBody] BulkCreateQuestionsRequest req)
        {
            var collegeId = GetCollegeId();
            var userId = GetUserId();
            if (collegeId == 0 || userId == 0) return Unauthorized();
            if (req.Questions == null || req.Questions.Count == 0)
                return BadRequest(new { message = "No question rows provided." });

            await using var conn = new SqlConnection(ConnStr);
            await conn.OpenAsync();

            int createdCount = 0;
            int skippedCount = 0;
            var errors = new List<string>();

            const string sql = @"
                INSERT INTO Questions (CollegeId, CreatedByUserId, Subject, Topic, Difficulty, QuestionType,
                                       QuestionText, OptionA, OptionB, OptionC, OptionD, CorrectOption, Marks, Explanation)
                VALUES (@cid, @uid, @subj, @topic, @diff, @qtype, @qtext, @a, @b, @c, @d, @ans, @marks, @exp)";

            for (int i = 0; i < req.Questions.Count; i++)
            {
                var q = req.Questions[i];
                var rowNum = i + 1;
                if (string.IsNullOrWhiteSpace(q.Subject) || string.IsNullOrWhiteSpace(q.QuestionText) ||
                    string.IsNullOrWhiteSpace(q.OptionA) || string.IsNullOrWhiteSpace(q.OptionB))
                {
                    skippedCount++;
                    errors.Add($"Row {rowNum}: missing subject, questionText, optionA, or optionB.");
                    continue;
                }

                var correct = (q.CorrectOption ?? "A").Trim().ToUpperInvariant();
                if (correct is not ("A" or "B" or "C" or "D"))
                {
                    skippedCount++;
                    errors.Add($"Row {rowNum}: invalid correctOption '{q.CorrectOption}' (must be A, B, C, or D).");
                    continue;
                }

                try
                {
                    await using var cmd = new SqlCommand(sql, conn);
                    cmd.Parameters.AddWithValue("@cid", collegeId);
                    cmd.Parameters.AddWithValue("@uid", userId);
                    cmd.Parameters.AddWithValue("@subj", q.Subject.Trim());
                    cmd.Parameters.AddWithValue("@topic", (q.Topic ?? "").Trim());
                    cmd.Parameters.AddWithValue("@diff", string.IsNullOrWhiteSpace(q.Difficulty) ? "Medium" : q.Difficulty.Trim());
                    cmd.Parameters.AddWithValue("@qtype", string.IsNullOrWhiteSpace(q.QuestionType) ? "MCQ" : q.QuestionType.Trim());
                    cmd.Parameters.AddWithValue("@qtext", q.QuestionText.Trim());
                    cmd.Parameters.AddWithValue("@a", q.OptionA.Trim());
                    cmd.Parameters.AddWithValue("@b", q.OptionB.Trim());
                    cmd.Parameters.AddWithValue("@c", (q.OptionC ?? "").Trim());
                    cmd.Parameters.AddWithValue("@d", (q.OptionD ?? "").Trim());
                    cmd.Parameters.AddWithValue("@ans", correct);
                    cmd.Parameters.AddWithValue("@marks", q.Marks > 0 ? q.Marks : 1);
                    cmd.Parameters.AddWithValue("@exp", (q.Explanation ?? "").Trim());
                    await cmd.ExecuteNonQueryAsync();
                    createdCount++;
                }
                catch (Exception ex)
                {
                    skippedCount++;
                    errors.Add($"Row {rowNum}: {ex.Message}");
                }
            }

            await _audit.LogAsync("Teacher Question Bank",
                $"Bulk question upload: {createdCount} created, {skippedCount} skipped. CollegeId={collegeId}", "Success");

            return Ok(new { createdCount, skippedCount, errors });
        }

        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        // DELETE /api/teacher/questions/{id}
        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        [HttpDelete("questions/{id}")]
        public async Task<IActionResult> DeleteQuestion(int id)
        {
            var collegeId = GetCollegeId();
            if (collegeId == 0) return Unauthorized();

            await using var conn = new SqlConnection(ConnStr);
            await conn.OpenAsync();

            await using var cmd = new SqlCommand("UPDATE Questions SET IsDeleted=1 WHERE QuestionId=@id AND CollegeId=@cid", conn);
            cmd.Parameters.AddWithValue("@id", id);
            cmd.Parameters.AddWithValue("@cid", collegeId);
            var rows = await cmd.ExecuteNonQueryAsync();
            if (rows == 0) return NotFound();

            return Ok(new { message = "Question removed." });
        }

        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        // GET /api/teacher/exams
        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        [HttpGet("exams")]
        public async Task<IActionResult> GetExams()
        {
            var collegeId = GetCollegeId();
            if (collegeId == 0) return Unauthorized();

            await using var conn = new SqlConnection(ConnStr);
            await conn.OpenAsync();

            const string sql = @"
                SELECT e.ExamId, e.Title, e.Subject, e.Course, e.Semester, e.DurationMinutes,
                       e.TotalMarks, e.PassingMarks, e.Status, e.AllowTabSwitchLimit, e.CreatedAt,
                       (SELECT COUNT(*) FROM ExamQuestions eq WHERE eq.ExamId=e.ExamId) AS QuestionCount,
                       (SELECT COUNT(*) FROM ExamAttempts ea WHERE ea.ExamId=e.ExamId AND ea.Status IN ('Submitted','AutoSubmitted')) AS AttemptCount
                FROM Exams e
                WHERE e.CollegeId=@cid AND e.IsDeleted=0
                ORDER BY e.CreatedAt DESC";

            var exams = new List<object>();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@cid", collegeId);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                exams.Add(new
                {
                    examId = r.GetInt32(0),
                    title = r["Title"].ToString()!,
                    subject = r["Subject"].ToString()!,
                    course = r["Course"]?.ToString() ?? "",
                    semester = r["Semester"]?.ToString() ?? "",
                    durationMinutes = r.GetInt32(r.GetOrdinal("DurationMinutes")),
                    totalMarks = r.GetInt32(r.GetOrdinal("TotalMarks")),
                    passingMarks = r.GetInt32(r.GetOrdinal("PassingMarks")),
                    status = r["Status"].ToString()!,
                    allowTabSwitchLimit = r.GetInt32(r.GetOrdinal("AllowTabSwitchLimit")),
                    questionCount = r.GetInt32(r.GetOrdinal("QuestionCount")),
                    attemptCount = r.GetInt32(r.GetOrdinal("AttemptCount")),
                    createdAt = r.GetDateTime(r.GetOrdinal("CreatedAt"))
                });
            }

            return Ok(new { exams });
        }

        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        // POST /api/teacher/exams
        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        [HttpPost("exams")]
        public async Task<IActionResult> SaveExam([FromBody] SaveExamRequest req)
        {
            var collegeId = GetCollegeId();
            var userId = GetUserId();
            if (collegeId == 0 || userId == 0) return Unauthorized();
            if (string.IsNullOrWhiteSpace(req.Title) || string.IsNullOrWhiteSpace(req.Subject))
                return BadRequest(new { message = "Title and Subject are required." });

            var qIds = (req.QuestionIds ?? new List<int>()).Distinct().ToList();
            if (qIds.Count == 0)
                return BadRequest(new { message = "Select at least one question for the exam." });

            await using var conn = new SqlConnection(ConnStr);
            await conn.OpenAsync();

            // Compute TotalMarks from selected questions belonging to this college
            int totalMarks = 0;
            var validQuestions = new List<(int Id, int Marks)>();
            var idParams = string.Join(",", qIds.Select((_, idx) => $"@q{idx}"));
            var qSql = $"SELECT QuestionId, Marks FROM Questions WHERE CollegeId=@cid AND IsDeleted=0 AND QuestionId IN ({idParams})";
            await using (var cmd = new SqlCommand(qSql, conn))
            {
                cmd.Parameters.AddWithValue("@cid", collegeId);
                for (int i = 0; i < qIds.Count; i++) cmd.Parameters.AddWithValue($"@q{i}", qIds[i]);
                await using var r = await cmd.ExecuteReaderAsync();
                while (await r.ReadAsync())
                {
                    var qm = r.GetInt32(1);
                    validQuestions.Add((r.GetInt32(0), qm));
                    totalMarks += qm;
                }
            }

            if (validQuestions.Count == 0)
                return BadRequest(new { message = "No valid questions found." });

            var status = req.Publish ? "Published" : "Draft";
            var passing = req.PassingMarks > 0 ? Math.Min(req.PassingMarks, totalMarks) : Math.Max(1, totalMarks / 2);

            await using var tx = await conn.BeginTransactionAsync();
            try
            {
                const string insertExam = @"
                    INSERT INTO Exams (CollegeId, CreatedByUserId, Title, Subject, Course, Semester, Description,
                                       DurationMinutes, TotalMarks, PassingMarks, Status, AllowTabSwitchLimit)
                    OUTPUT INSERTED.ExamId
                    VALUES (@cid, @uid, @title, @subj, @course, @sem, @desc, @dur, @tm, @pm, @status, @tab)";

                int examId;
                await using (var cmd = new SqlCommand(insertExam, conn, (SqlTransaction)tx))
                {
                    cmd.Parameters.AddWithValue("@cid", collegeId);
                    cmd.Parameters.AddWithValue("@uid", userId);
                    cmd.Parameters.AddWithValue("@title", req.Title.Trim());
                    cmd.Parameters.AddWithValue("@subj", req.Subject.Trim());
                    cmd.Parameters.AddWithValue("@course", (req.Course ?? "").Trim());
                    cmd.Parameters.AddWithValue("@sem", (req.Semester ?? "").Trim());
                    cmd.Parameters.AddWithValue("@desc", (req.Description ?? "").Trim());
                    cmd.Parameters.AddWithValue("@dur", req.DurationMinutes > 0 ? req.DurationMinutes : 30);
                    cmd.Parameters.AddWithValue("@tm", totalMarks);
                    cmd.Parameters.AddWithValue("@pm", passing);
                    cmd.Parameters.AddWithValue("@status", status);
                    cmd.Parameters.AddWithValue("@tab", req.AllowTabSwitchLimit > 0 ? req.AllowTabSwitchLimit : 3);
                    examId = (int)(await cmd.ExecuteScalarAsync())!;
                }

                for (int i = 0; i < validQuestions.Count; i++)
                {
                    const string eqSql = "INSERT INTO ExamQuestions (ExamId, QuestionId, QuestionOrder, Marks) VALUES (@eid, @qid, @ord, @m)";
                    await using var cmd = new SqlCommand(eqSql, conn, (SqlTransaction)tx);
                    cmd.Parameters.AddWithValue("@eid", examId);
                    cmd.Parameters.AddWithValue("@qid", validQuestions[i].Id);
                    cmd.Parameters.AddWithValue("@ord", i + 1);
                    cmd.Parameters.AddWithValue("@m", validQuestions[i].Marks);
                    await cmd.ExecuteNonQueryAsync();
                }

                await tx.CommitAsync();
                await _audit.LogAsync("Teacher Exam Builder", $"Created exam '{req.Title.Trim()}' ({status}) CollegeId={collegeId}", "Success");
                return Ok(new { examId, status, totalMarks, message = $"Exam saved as {status}." });
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }

        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        // POST /api/teacher/exams/{id}/status
        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        [HttpPost("exams/{id}/status")]
        public async Task<IActionResult> SetExamStatus(int id, [FromBody] ExamStatusRequest req)
        {
            var collegeId = GetCollegeId();
            if (collegeId == 0) return Unauthorized();
            if (req.Status is not ("Draft" or "Published" or "Closed"))
                return BadRequest(new { message = "Invalid status." });

            await using var conn = new SqlConnection(ConnStr);
            await conn.OpenAsync();

            await using var cmd = new SqlCommand("UPDATE Exams SET Status=@s WHERE ExamId=@id AND CollegeId=@cid AND IsDeleted=0", conn);
            cmd.Parameters.AddWithValue("@s", req.Status);
            cmd.Parameters.AddWithValue("@id", id);
            cmd.Parameters.AddWithValue("@cid", collegeId);
            if (await cmd.ExecuteNonQueryAsync() == 0) return NotFound();

            await _audit.LogAsync("Teacher Exams", $"ExamId={id} status changed to {req.Status} CollegeId={collegeId}", "Success");
            return Ok(new { message = $"Exam is now {req.Status}." });
        }

        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        // GET /api/teacher/exams/{id}/results
        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        [HttpGet("exams/{id}/results")]
        public async Task<IActionResult> GetExamResults(int id)
        {
            var collegeId = GetCollegeId();
            if (collegeId == 0) return Unauthorized();

            await using var conn = new SqlConnection(ConnStr);
            await conn.OpenAsync();

            const string sql = @"
                SELECT ea.AttemptId, u.FirstName + ' ' + u.LastName AS StudentName, u.Email,
                       ISNULL(u.RollNumber,'') AS RollNumber, ea.Score, ea.TotalMarks,
                       ea.TabSwitchCount, ea.Status, ea.StartedAt, ea.SubmittedAt
                FROM ExamAttempts ea
                INNER JOIN Users u ON u.UserId = ea.StudentUserId
                WHERE ea.ExamId=@eid AND ea.CollegeId=@cid
                ORDER BY ea.SubmittedAt DESC, ea.StartedAt DESC";

            var attempts = new List<object>();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@eid", id);
            cmd.Parameters.AddWithValue("@cid", collegeId);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                attempts.Add(new
                {
                    attemptId = r.GetInt32(0),
                    studentName = r["StudentName"].ToString()!,
                    email = r["Email"].ToString()!,
                    rollNumber = r["RollNumber"].ToString()!,
                    score = r.GetInt32(r.GetOrdinal("Score")),
                    totalMarks = r.GetInt32(r.GetOrdinal("TotalMarks")),
                    tabSwitchCount = r.GetInt32(r.GetOrdinal("TabSwitchCount")),
                    status = r["Status"].ToString()!,
                    startedAt = r.GetDateTime(r.GetOrdinal("StartedAt")),
                    submittedAt = r["SubmittedAt"] == DBNull.Value ? (DateTime?)null : Convert.ToDateTime(r["SubmittedAt"])
                });
            }

            return Ok(new { attempts });
        }

        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        // GET /api/teacher/exams/{id}/results/export?format=excel|pdf|csv
        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        [HttpGet("exams/{id}/results/export")]
        public async Task<IActionResult> ExportExamResults(int id, [FromQuery] string format = "excel")
        {
            var collegeId = GetCollegeId();
            if (collegeId == 0) return Unauthorized();

            await using var conn = new SqlConnection(ConnStr);
            await conn.OpenAsync();

            string examTitle = $"Exam-{id}";
            int passingMarks = 0;
            await using (var ec = new SqlCommand("SELECT Title, PassingMarks FROM Exams WHERE ExamId=@eid AND CollegeId=@cid AND IsDeleted=0", conn))
            {
                ec.Parameters.AddWithValue("@eid", id);
                ec.Parameters.AddWithValue("@cid", collegeId);
                await using var er = await ec.ExecuteReaderAsync();
                if (!await er.ReadAsync()) return NotFound();
                examTitle = er.GetString(0);
                passingMarks = er.GetInt32(1);
            }

            const string sql = @"
                SELECT u.FirstName + ' ' + u.LastName AS StudentName, ISNULL(u.RollNumber,'') AS RollNumber,
                       u.Email, ea.Score, ea.TotalMarks, ea.TabSwitchCount, ea.Status, ea.SubmittedAt
                FROM ExamAttempts ea
                INNER JOIN Users u ON u.UserId = ea.StudentUserId
                WHERE ea.ExamId=@eid AND ea.CollegeId=@cid
                ORDER BY ea.SubmittedAt DESC, ea.StartedAt DESC";

            var cols = new[] { "Student", "Roll No", "Email", "Score", "Total Marks", "Result", "Tab Switches", "Status", "Submitted" };
            var rows = new List<string[]>();

            await using (var cmd = new SqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("@eid", id);
                cmd.Parameters.AddWithValue("@cid", collegeId);
                await using var r = await cmd.ExecuteReaderAsync();
                while (await r.ReadAsync())
                {
                    int score = r.GetInt32(3);
                    int total = r.GetInt32(4);
                    rows.Add(new[]
                    {
                        r.GetString(0),
                        r.GetString(1),
                        r.GetString(2),
                        score.ToString(),
                        total.ToString(),
                        score >= passingMarks ? "Passed" : "Failed",
                        r.GetInt32(5).ToString(),
                        r.GetString(6),
                        r.IsDBNull(7) ? "" : r.GetDateTime(7).ToString("yyyy-MM-dd HH:mm")
                    });
                }
            }

            var file = ReportExportHelper.BuildExport($"{examTitle} Results", "ExamResults", $"exam-{id}-results", cols, rows, format);
            return File(file.Content, file.ContentType, file.FileName);
        }

        public record CreateQuestionRequest(string Subject, string? Topic, string? Difficulty, string? QuestionType, string QuestionText, string OptionA, string OptionB, string? OptionC, string? OptionD, string CorrectOption, int Marks, string? Explanation);
        public record BulkCreateQuestionsRequest(List<CreateQuestionRequest> Questions);
        public record SaveExamRequest(string Title, string Subject, string? Course, string? Semester, string? Description, int DurationMinutes, int PassingMarks, int AllowTabSwitchLimit, bool Publish, List<int> QuestionIds);
        public record ExamStatusRequest(string Status);
    }
}
