using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using OnlineExaminationSystemAPI.Services;
using System.Security.Claims;

namespace OnlineExaminationSystemAPI.Controllers
{
    [ApiController]
    [Route("api/student")]
    [Authorize]
    public class StudentController : ControllerBase
    {
        private readonly IConfiguration _configuration;
        private readonly IAuditLogService _audit;

        public StudentController(IConfiguration configuration, IAuditLogService audit)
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
        // GET /api/student/dashboard
        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        [HttpGet("dashboard")]
        public async Task<IActionResult> GetDashboard()
        {
            var collegeId = GetCollegeId();
            var userId = GetUserId();
            if (collegeId == 0 || userId == 0) return Unauthorized();

            await using var conn = new SqlConnection(ConnStr);
            await conn.OpenAsync();

            int availableExams = 0, completedExams = 0;
            double avgPct = 0, bestPct = 0;

            const string kpiSql = @"
                SELECT
                    (SELECT COUNT(*) FROM Exams WHERE CollegeId=@cid AND Status='Published' AND IsDeleted=0) AS AvailableExams,
                    (SELECT COUNT(*) FROM ExamAttempts WHERE StudentUserId=@uid AND Status IN ('Submitted','AutoSubmitted')) AS CompletedExams,
                    (SELECT ISNULL(AVG(CASE WHEN TotalMarks>0 THEN (Score*100.0)/TotalMarks ELSE 0 END), 0)
                     FROM ExamAttempts WHERE StudentUserId=@uid AND Status IN ('Submitted','AutoSubmitted')) AS AvgPct,
                    (SELECT ISNULL(MAX(CASE WHEN TotalMarks>0 THEN (Score*100.0)/TotalMarks ELSE 0 END), 0)
                     FROM ExamAttempts WHERE StudentUserId=@uid AND Status IN ('Submitted','AutoSubmitted')) AS BestPct";

            await using (var cmd = new SqlCommand(kpiSql, conn))
            {
                cmd.Parameters.AddWithValue("@cid", collegeId);
                cmd.Parameters.AddWithValue("@uid", userId);
                await using var r = await cmd.ExecuteReaderAsync();
                if (await r.ReadAsync())
                {
                    availableExams = r.GetInt32(0);
                    completedExams = r.GetInt32(1);
                    avgPct = Math.Round(Convert.ToDouble(r[2]), 1);
                    bestPct = Math.Round(Convert.ToDouble(r[3]), 1);
                }
            }

            string studentName = "Student";
            await using (var cmd = new SqlCommand("SELECT FirstName + ' ' + LastName FROM Users WHERE UserId=@uid", conn))
            {
                cmd.Parameters.AddWithValue("@uid", userId);
                studentName = (await cmd.ExecuteScalarAsync())?.ToString() ?? "Student";
            }

            var exams = new List<object>();
            const string examsSql = @"
                SELECT TOP 5 e.ExamId, e.Title, e.Subject, e.DurationMinutes, e.TotalMarks,
                       (SELECT COUNT(*) FROM ExamQuestions eq WHERE eq.ExamId=e.ExamId) AS QuestionCount,
                       (SELECT TOP 1 ea.Status FROM ExamAttempts ea WHERE ea.ExamId=e.ExamId AND ea.StudentUserId=@uid ORDER BY ea.AttemptId DESC) AS AttemptStatus
                FROM Exams e
                WHERE e.CollegeId=@cid AND e.Status='Published' AND e.IsDeleted=0
                ORDER BY e.CreatedAt DESC";

            await using (var cmd = new SqlCommand(examsSql, conn))
            {
                cmd.Parameters.AddWithValue("@cid", collegeId);
                cmd.Parameters.AddWithValue("@uid", userId);
                await using var r = await cmd.ExecuteReaderAsync();
                while (await r.ReadAsync())
                {
                    exams.Add(new
                    {
                        examId = r.GetInt32(0),
                        title = r["Title"].ToString()!,
                        subject = r["Subject"].ToString()!,
                        durationMinutes = r.GetInt32(r.GetOrdinal("DurationMinutes")),
                        totalMarks = r.GetInt32(r.GetOrdinal("TotalMarks")),
                        questionCount = r.GetInt32(r.GetOrdinal("QuestionCount")),
                        attemptStatus = r["AttemptStatus"] == DBNull.Value ? null : r["AttemptStatus"].ToString()
                    });
                }
            }

            return Ok(new
            {
                studentName,
                stats = new[]
                {
                    new { icon="📝", iconColor="blue",   value=availableExams.ToString(), label="Available Exams" },
                    new { icon="✅", iconColor="green",  value=completedExams.ToString(), label="Completed Exams" },
                    new { icon="📈", iconColor="orange", value=$"{avgPct}%",              label="Average Score"   },
                    new { icon="🏆", iconColor="purple", value=$"{bestPct}%",             label="Best Score"      },
                },
                exams
            });
        }

        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        // GET /api/student/exams
        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        [HttpGet("exams")]
        public async Task<IActionResult> GetMyExams()
        {
            var collegeId = GetCollegeId();
            var userId = GetUserId();
            if (collegeId == 0 || userId == 0) return Unauthorized();

            await using var conn = new SqlConnection(ConnStr);
            await conn.OpenAsync();

            const string sql = @"
                SELECT e.ExamId, e.Title, e.Subject, e.Course, e.Semester, e.Description,
                       e.DurationMinutes, e.TotalMarks, e.PassingMarks, e.AllowTabSwitchLimit,
                       (SELECT COUNT(*) FROM ExamQuestions eq WHERE eq.ExamId=e.ExamId) AS QuestionCount,
                       a.AttemptId, a.Status AS AttemptStatus, a.Score
                FROM Exams e
                OUTER APPLY (
                    SELECT TOP 1 AttemptId, Status, Score
                    FROM ExamAttempts ea
                    WHERE ea.ExamId=e.ExamId AND ea.StudentUserId=@uid
                    ORDER BY ea.AttemptId DESC
                ) a
                WHERE e.CollegeId=@cid AND e.Status='Published' AND e.IsDeleted=0
                ORDER BY e.CreatedAt DESC";

            var exams = new List<object>();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@cid", collegeId);
            cmd.Parameters.AddWithValue("@uid", userId);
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
                    description = r["Description"]?.ToString() ?? "",
                    durationMinutes = r.GetInt32(r.GetOrdinal("DurationMinutes")),
                    totalMarks = r.GetInt32(r.GetOrdinal("TotalMarks")),
                    passingMarks = r.GetInt32(r.GetOrdinal("PassingMarks")),
                    allowTabSwitchLimit = r.GetInt32(r.GetOrdinal("AllowTabSwitchLimit")),
                    questionCount = r.GetInt32(r.GetOrdinal("QuestionCount")),
                    attemptId = r["AttemptId"] == DBNull.Value ? (int?)null : Convert.ToInt32(r["AttemptId"]),
                    attemptStatus = r["AttemptStatus"] == DBNull.Value ? null : r["AttemptStatus"].ToString(),
                    score = r["Score"] == DBNull.Value ? (int?)null : Convert.ToInt32(r["Score"])
                });
            }

            return Ok(new { exams });
        }

        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        // POST /api/student/exams/{examId}/start
        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        [HttpPost("exams/{examId}/start")]
        public async Task<IActionResult> StartExam(int examId)
        {
            var collegeId = GetCollegeId();
            var userId = GetUserId();
            if (collegeId == 0 || userId == 0) return Unauthorized();

            await using var conn = new SqlConnection(ConnStr);
            await conn.OpenAsync();

            // Load exam
            string? title = null, subject = null;
            int duration = 30, totalMarks = 0, tabLimit = 3;
            const string examSql = @"
                SELECT Title, Subject, DurationMinutes, TotalMarks, AllowTabSwitchLimit
                FROM Exams
                WHERE ExamId=@eid AND CollegeId=@cid AND Status='Published' AND IsDeleted=0";
            await using (var cmd = new SqlCommand(examSql, conn))
            {
                cmd.Parameters.AddWithValue("@eid", examId);
                cmd.Parameters.AddWithValue("@cid", collegeId);
                await using var r = await cmd.ExecuteReaderAsync();
                if (!await r.ReadAsync()) return NotFound(new { message = "Published exam not found." });
                title = r["Title"].ToString()!;
                subject = r["Subject"].ToString()!;
                duration = r.GetInt32(2);
                totalMarks = r.GetInt32(3);
                tabLimit = r.GetInt32(4);
            }

            // Check if already submitted
            await using (var cmd = new SqlCommand(
                "SELECT TOP 1 AttemptId, Status FROM ExamAttempts WHERE ExamId=@eid AND StudentUserId=@uid ORDER BY AttemptId DESC", conn))
            {
                cmd.Parameters.AddWithValue("@eid", examId);
                cmd.Parameters.AddWithValue("@uid", userId);
                await using var r = await cmd.ExecuteReaderAsync();
                if (await r.ReadAsync())
                {
                    var st = r["Status"].ToString()!;
                    if (st != "InProgress")
                        return Conflict(new { message = "You have already completed this exam.", attemptId = r.GetInt32(0) });
                }
            }

            // Resume or create InProgress attempt
            int attemptId = 0;
            int tabSwitchCount = 0;
            DateTime startedAt = DateTime.UtcNow;

            await using (var cmd = new SqlCommand(
                "SELECT TOP 1 AttemptId, StartedAt, TabSwitchCount FROM ExamAttempts WHERE ExamId=@eid AND StudentUserId=@uid AND Status='InProgress' ORDER BY AttemptId DESC", conn))
            {
                cmd.Parameters.AddWithValue("@eid", examId);
                cmd.Parameters.AddWithValue("@uid", userId);
                await using var r = await cmd.ExecuteReaderAsync();
                if (await r.ReadAsync())
                {
                    attemptId = r.GetInt32(0);
                    startedAt = r.GetDateTime(1);
                    tabSwitchCount = r.GetInt32(2);
                }
            }

            if (attemptId == 0)
            {
                const string ins = @"
                    INSERT INTO ExamAttempts (ExamId, CollegeId, StudentUserId, TotalMarks, Status)
                    OUTPUT INSERTED.AttemptId, INSERTED.StartedAt
                    VALUES (@eid, @cid, @uid, @tm, 'InProgress')";
                await using var cmd = new SqlCommand(ins, conn);
                cmd.Parameters.AddWithValue("@eid", examId);
                cmd.Parameters.AddWithValue("@cid", collegeId);
                cmd.Parameters.AddWithValue("@uid", userId);
                cmd.Parameters.AddWithValue("@tm", totalMarks);
                await using var r = await cmd.ExecuteReaderAsync();
                if (await r.ReadAsync())
                {
                    attemptId = r.GetInt32(0);
                    startedAt = r.GetDateTime(1);
                }
            }

            // Load questions (without CorrectOption)
            var questions = new List<object>();
            const string qSql = @"
                SELECT q.QuestionId, q.QuestionType, q.QuestionText, q.OptionA, q.OptionB, q.OptionC, q.OptionD, eq.Marks, eq.QuestionOrder
                FROM ExamQuestions eq
                INNER JOIN Questions q ON q.QuestionId = eq.QuestionId
                WHERE eq.ExamId=@eid
                ORDER BY eq.QuestionOrder ASC";
            await using (var cmd = new SqlCommand(qSql, conn))
            {
                cmd.Parameters.AddWithValue("@eid", examId);
                await using var r = await cmd.ExecuteReaderAsync();
                while (await r.ReadAsync())
                {
                    questions.Add(new
                    {
                        questionId = r.GetInt32(0),
                        questionType = r["QuestionType"].ToString()!,
                        questionText = r["QuestionText"].ToString()!,
                        optionA = r["OptionA"].ToString()!,
                        optionB = r["OptionB"].ToString()!,
                        optionC = r["OptionC"]?.ToString() ?? "",
                        optionD = r["OptionD"]?.ToString() ?? "",
                        marks = r.GetInt32(7),
                        questionOrder = r.GetInt32(8)
                    });
                }
            }

            // Load saved answers
            var savedAnswers = new Dictionary<int, string>();
            await using (var cmd = new SqlCommand("SELECT QuestionId, SelectedOption FROM ExamAnswers WHERE AttemptId=@aid AND SelectedOption IS NOT NULL", conn))
            {
                cmd.Parameters.AddWithValue("@aid", attemptId);
                await using var r = await cmd.ExecuteReaderAsync();
                while (await r.ReadAsync())
                    savedAnswers[r.GetInt32(0)] = r.GetString(1).Trim();
            }

            startedAt = DateTime.SpecifyKind(startedAt, DateTimeKind.Utc);
            var remainingSeconds = Math.Max(0, (int)(startedAt.AddMinutes(duration) - DateTime.UtcNow).TotalSeconds);

            return Ok(new
            {
                attemptId,
                exam = new { examId, title, subject, durationMinutes = duration, totalMarks, allowTabSwitchLimit = tabLimit, startedAt, remainingSeconds, tabSwitchCount },
                questions,
                savedAnswers
            });
        }

        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        // POST /api/student/attempts/{attemptId}/answer
        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        [HttpPost("attempts/{attemptId}/answer")]
        public async Task<IActionResult> SaveAnswer(int attemptId, [FromBody] SaveAnswerRequest req)
        {
            var userId = GetUserId();
            if (userId == 0) return Unauthorized();

            var opt = string.IsNullOrWhiteSpace(req.SelectedOption) ? null : req.SelectedOption.Trim().ToUpperInvariant();
            await using var conn = new SqlConnection(ConnStr);
            await conn.OpenAsync();

            // Verify attempt belongs to student and is InProgress
            await using (var chk = new SqlCommand("SELECT Status FROM ExamAttempts WHERE AttemptId=@aid AND StudentUserId=@uid", conn))
            {
                chk.Parameters.AddWithValue("@aid", attemptId);
                chk.Parameters.AddWithValue("@uid", userId);
                var st = (await chk.ExecuteScalarAsync())?.ToString();
                if (st == null) return NotFound();
                if (st != "InProgress") return BadRequest(new { message = "Attempt already submitted." });
            }

            const string upsert = @"
                IF EXISTS (SELECT 1 FROM ExamAnswers WHERE AttemptId=@aid AND QuestionId=@qid)
                    UPDATE ExamAnswers SET SelectedOption=@opt, UpdatedAt=GETUTCDATE() WHERE AttemptId=@aid AND QuestionId=@qid
                ELSE
                    INSERT INTO ExamAnswers (AttemptId, QuestionId, SelectedOption) VALUES (@aid, @qid, @opt)";

            await using var cmd = new SqlCommand(upsert, conn);
            cmd.Parameters.AddWithValue("@aid", attemptId);
            cmd.Parameters.AddWithValue("@qid", req.QuestionId);
            cmd.Parameters.AddWithValue("@opt", (object?)opt ?? DBNull.Value);
            await cmd.ExecuteNonQueryAsync();

            return Ok(new { saved = true });
        }

        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        // POST /api/student/attempts/{attemptId}/tab-switch
        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        [HttpPost("attempts/{attemptId}/tab-switch")]
        public async Task<IActionResult> RecordTabSwitch(int attemptId)
        {
            var userId = GetUserId();
            if (userId == 0) return Unauthorized();

            await using var conn = new SqlConnection(ConnStr);
            await conn.OpenAsync();

            const string sql = @"
                UPDATE ea
                SET ea.TabSwitchCount = ea.TabSwitchCount + 1
                OUTPUT INSERTED.TabSwitchCount, e.AllowTabSwitchLimit
                FROM ExamAttempts ea
                INNER JOIN Exams e ON e.ExamId = ea.ExamId
                WHERE ea.AttemptId=@aid AND ea.StudentUserId=@uid AND ea.Status='InProgress'";

            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@aid", attemptId);
            cmd.Parameters.AddWithValue("@uid", userId);
            await using var r = await cmd.ExecuteReaderAsync();
            if (!await r.ReadAsync()) return NotFound();

            var count = r.GetInt32(0);
            var limit = r.GetInt32(1);
            return Ok(new { tabSwitchCount = count, allowTabSwitchLimit = limit, autoSubmit = count >= limit });
        }

        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        // POST /api/student/attempts/{attemptId}/submit
        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        [HttpPost("attempts/{attemptId}/submit")]
        public async Task<IActionResult> SubmitExam(int attemptId, [FromBody] SubmitExamRequest? req = null)
        {
            var collegeId = GetCollegeId();
            var userId = GetUserId();
            if (collegeId == 0 || userId == 0) return Unauthorized();

            await using var conn = new SqlConnection(ConnStr);
            await conn.OpenAsync();

            int examId = 0, passingMarks = 0;
            await using (var chk = new SqlCommand(@"
                SELECT ea.ExamId, ea.Status, e.PassingMarks
                FROM ExamAttempts ea
                INNER JOIN Exams e ON e.ExamId = ea.ExamId
                WHERE ea.AttemptId=@aid AND ea.StudentUserId=@uid", conn))
            {
                chk.Parameters.AddWithValue("@aid", attemptId);
                chk.Parameters.AddWithValue("@uid", userId);
                await using var r = await chk.ExecuteReaderAsync();
                if (!await r.ReadAsync()) return NotFound();
                examId = r.GetInt32(0);
                if (r.GetString(1) != "InProgress") return BadRequest(new { message = "Attempt already submitted." });
                passingMarks = r.GetInt32(2);
            }

            // Grade answers
            const string gradeSql = @"
                SELECT eq.QuestionId, eq.Marks, q.CorrectOption, ea.SelectedOption
                FROM ExamQuestions eq
                INNER JOIN Questions q ON q.QuestionId = eq.QuestionId
                LEFT JOIN ExamAnswers ea ON ea.AttemptId=@aid AND ea.QuestionId = eq.QuestionId
                WHERE eq.ExamId=@eid";

            var updates = new List<(int QId, bool IsCorrect, int MarksAwarded)>();
            int totalScore = 0, totalMarks = 0;

            await using (var cmd = new SqlCommand(gradeSql, conn))
            {
                cmd.Parameters.AddWithValue("@aid", attemptId);
                cmd.Parameters.AddWithValue("@eid", examId);
                await using var r = await cmd.ExecuteReaderAsync();
                while (await r.ReadAsync())
                {
                    int qid = r.GetInt32(0);
                    int marks = r.GetInt32(1);
                    string correct = r.GetString(2).Trim().ToUpperInvariant();
                    string? selected = r["SelectedOption"] == DBNull.Value ? null : r["SelectedOption"].ToString()!.Trim().ToUpperInvariant();
                    bool isCorrect = selected != null && selected == correct;
                    int awarded = isCorrect ? marks : 0;
                    totalMarks += marks;
                    totalScore += awarded;
                    updates.Add((qid, isCorrect, awarded));
                }
            }

            foreach (var u in updates)
            {
                const string updAns = @"
                    IF EXISTS (SELECT 1 FROM ExamAnswers WHERE AttemptId=@aid AND QuestionId=@qid)
                        UPDATE ExamAnswers SET IsCorrect=@ic, MarksAwarded=@ma WHERE AttemptId=@aid AND QuestionId=@qid
                    ELSE
                        INSERT INTO ExamAnswers (AttemptId, QuestionId, SelectedOption, IsCorrect, MarksAwarded) VALUES (@aid, @qid, NULL, @ic, @ma)";
                await using var cmd = new SqlCommand(updAns, conn);
                cmd.Parameters.AddWithValue("@aid", attemptId);
                cmd.Parameters.AddWithValue("@qid", u.QId);
                cmd.Parameters.AddWithValue("@ic", u.IsCorrect);
                cmd.Parameters.AddWithValue("@ma", u.MarksAwarded);
                await cmd.ExecuteNonQueryAsync();
            }

            var finalStatus = req?.AutoSubmitted == true ? "AutoSubmitted" : "Submitted";
            await using (var cmd = new SqlCommand(
                "UPDATE ExamAttempts SET Status=@st, Score=@sc, TotalMarks=@tm, SubmittedAt=GETUTCDATE() WHERE AttemptId=@aid", conn))
            {
                cmd.Parameters.AddWithValue("@st", finalStatus);
                cmd.Parameters.AddWithValue("@sc", totalScore);
                cmd.Parameters.AddWithValue("@tm", totalMarks);
                cmd.Parameters.AddWithValue("@aid", attemptId);
                await cmd.ExecuteNonQueryAsync();
            }

            await _audit.LogAsync("Student Exam", $"AttemptId={attemptId} {finalStatus} ({totalScore}/{totalMarks}) CollegeId={collegeId}", "Success");

            return Ok(new { attemptId, status = finalStatus, score = totalScore, totalMarks, passed = totalScore >= passingMarks });
        }

        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        // GET /api/student/results
        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        [HttpGet("results")]
        public async Task<IActionResult> GetResults()
        {
            var userId = GetUserId();
            if (userId == 0) return Unauthorized();

            await using var conn = new SqlConnection(ConnStr);
            await conn.OpenAsync();

            const string sql = @"
                SELECT ea.AttemptId, ea.ExamId, e.Title, e.Subject, ea.Score, ea.TotalMarks,
                       e.PassingMarks, ea.TabSwitchCount, ea.Status, ea.SubmittedAt
                FROM ExamAttempts ea
                INNER JOIN Exams e ON e.ExamId = ea.ExamId
                WHERE ea.StudentUserId=@uid AND ea.Status IN ('Submitted','AutoSubmitted')
                ORDER BY ea.SubmittedAt DESC";

            var results = new List<object>();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@uid", userId);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                int score = r.GetInt32(r.GetOrdinal("Score"));
                int passing = r.GetInt32(r.GetOrdinal("PassingMarks"));
                results.Add(new
                {
                    attemptId = r.GetInt32(0),
                    examId = r.GetInt32(1),
                    title = r["Title"].ToString()!,
                    subject = r["Subject"].ToString()!,
                    score,
                    totalMarks = r.GetInt32(r.GetOrdinal("TotalMarks")),
                    passingMarks = passing,
                    passed = score >= passing,
                    tabSwitchCount = r.GetInt32(r.GetOrdinal("TabSwitchCount")),
                    status = r["Status"].ToString()!,
                    submittedAt = r.GetDateTime(r.GetOrdinal("SubmittedAt"))
                });
            }

            return Ok(new { results });
        }

        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        // GET /api/student/results/{attemptId}
        // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
        [HttpGet("results/{attemptId}")]
        public async Task<IActionResult> GetResultDetail(int attemptId)
        {
            var userId = GetUserId();
            if (userId == 0) return Unauthorized();

            await using var conn = new SqlConnection(ConnStr);
            await conn.OpenAsync();

            int examId = 0, score = 0, totalMarks = 0, passingMarks = 0, tabSwitches = 0;
            string title = "", subject = "", status = "";
            DateTime? submittedAt = null;

            const string headSql = @"
                SELECT ea.ExamId, e.Title, e.Subject, ea.Score, ea.TotalMarks, e.PassingMarks, ea.TabSwitchCount, ea.Status, ea.SubmittedAt
                FROM ExamAttempts ea
                INNER JOIN Exams e ON e.ExamId = ea.ExamId
                WHERE ea.AttemptId=@aid AND ea.StudentUserId=@uid AND ea.Status IN ('Submitted','AutoSubmitted')";

            await using (var cmd = new SqlCommand(headSql, conn))
            {
                cmd.Parameters.AddWithValue("@aid", attemptId);
                cmd.Parameters.AddWithValue("@uid", userId);
                await using var r = await cmd.ExecuteReaderAsync();
                if (!await r.ReadAsync()) return NotFound();
                examId = r.GetInt32(0);
                title = r["Title"].ToString()!;
                subject = r["Subject"].ToString()!;
                score = r.GetInt32(3);
                totalMarks = r.GetInt32(4);
                passingMarks = r.GetInt32(5);
                tabSwitches = r.GetInt32(6);
                status = r.GetString(7);
                submittedAt = r["SubmittedAt"] == DBNull.Value ? null : Convert.ToDateTime(r["SubmittedAt"]);
            }

            var review = new List<object>();
            const string revSql = @"
                SELECT q.QuestionId, q.QuestionText, q.OptionA, q.OptionB, q.OptionC, q.OptionD,
                       q.CorrectOption, q.Explanation, eq.Marks,
                       ea.SelectedOption, ISNULL(ea.IsCorrect, 0) AS IsCorrect, ISNULL(ea.MarksAwarded, 0) AS MarksAwarded
                FROM ExamQuestions eq
                INNER JOIN Questions q ON q.QuestionId = eq.QuestionId
                LEFT JOIN ExamAnswers ea ON ea.AttemptId=@aid AND ea.QuestionId = eq.QuestionId
                WHERE eq.ExamId=@eid
                ORDER BY eq.QuestionOrder ASC";

            await using (var cmd = new SqlCommand(revSql, conn))
            {
                cmd.Parameters.AddWithValue("@aid", attemptId);
                cmd.Parameters.AddWithValue("@eid", examId);
                await using var r = await cmd.ExecuteReaderAsync();
                while (await r.ReadAsync())
                {
                    review.Add(new
                    {
                        questionId = r.GetInt32(0),
                        questionText = r["QuestionText"].ToString()!,
                        optionA = r["OptionA"].ToString()!,
                        optionB = r["OptionB"].ToString()!,
                        optionC = r["OptionC"]?.ToString() ?? "",
                        optionD = r["OptionD"]?.ToString() ?? "",
                        correctOption = r["CorrectOption"].ToString()!.Trim(),
                        explanation = r["Explanation"]?.ToString() ?? "",
                        marks = r.GetInt32(8),
                        selectedOption = r["SelectedOption"] == DBNull.Value ? null : r["SelectedOption"].ToString()!.Trim(),
                        isCorrect = Convert.ToBoolean(r["IsCorrect"]),
                        marksAwarded = r.GetInt32(11)
                    });
                }
            }

            return Ok(new
            {
                attemptId, examId, title, subject, score, totalMarks, passingMarks,
                passed = score >= passingMarks, tabSwitchCount = tabSwitches, status, submittedAt, review
            });
        }

        public record SaveAnswerRequest(int QuestionId, string? SelectedOption);
        public record SubmitExamRequest(bool AutoSubmitted = false);
    }
}
