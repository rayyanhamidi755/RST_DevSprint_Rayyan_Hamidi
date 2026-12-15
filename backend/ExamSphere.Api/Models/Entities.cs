namespace ExamSphere.Api.Models;

public static class Roles
{
    public const string Administrator = "Administrator";
    public const string Examiner = "Examiner";
    public const string Student = "Student";
}

public static class AttemptStatuses
{
    public const string InProgress = "InProgress";
    public const string Submitted = "Submitted";
    public const string AutoSubmitted = "AutoSubmitted";
}

public class AppUser
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string Role { get; set; } = Roles.Student;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public class Subject
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public ICollection<Question> Questions { get; set; } = new List<Question>();
}

public class Question
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SubjectId { get; set; }
    public Subject? Subject { get; set; }
    public string Text { get; set; } = string.Empty;
    public string Difficulty { get; set; } = "Medium";
    public decimal Marks { get; set; } = 1;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public ICollection<QuestionOption> Options { get; set; } = new List<QuestionOption>();
}

public class QuestionOption
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid QuestionId { get; set; }
    public Question? Question { get; set; }
    public string Text { get; set; } = string.Empty;
    public bool IsCorrect { get; set; }
}

public class Examination
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public Guid SubjectId { get; set; }
    public Subject? Subject { get; set; }
    public Guid CreatedById { get; set; }
    public AppUser? CreatedBy { get; set; }
    public DateTime StartsAtUtc { get; set; }
    public DateTime EndsAtUtc { get; set; }
    public int? DurationMinutes { get; set; }
    public decimal TotalMarks { get; set; }
    public decimal PassingMarks { get; set; }
    public bool IsPublished { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public ICollection<ExamQuestion> ExamQuestions { get; set; } = new List<ExamQuestion>();
    public ICollection<ExamAssignment> Assignments { get; set; } = new List<ExamAssignment>();
}

public class ExamQuestion
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ExamId { get; set; }
    public Examination? Exam { get; set; }
    public Guid QuestionId { get; set; }
    public Question? Question { get; set; }
    public int SortOrder { get; set; }
}

public class ExamAssignment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ExamId { get; set; }
    public Examination? Exam { get; set; }
    public Guid StudentId { get; set; }
    public AppUser? Student { get; set; }
    public DateTime AssignedAtUtc { get; set; } = DateTime.UtcNow;
}

public class ExamAttempt
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ExamId { get; set; }
    public Examination? Exam { get; set; }
    public Guid StudentId { get; set; }
    public AppUser? Student { get; set; }
    public DateTime StartedAtUtc { get; set; }
    public DateTime DeadlineAtUtc { get; set; }
    public DateTime? SubmittedAtUtc { get; set; }
    public string Status { get; set; } = AttemptStatuses.InProgress;
    public ICollection<StudentAnswer> Answers { get; set; } = new List<StudentAnswer>();
    public ICollection<ExamActivityLog> ActivityLogs { get; set; } = new List<ExamActivityLog>();
    public ExamResult? Result { get; set; }
}

public class StudentAnswer
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ExamAttemptId { get; set; }
    public ExamAttempt? ExamAttempt { get; set; }
    public Guid QuestionId { get; set; }
    public Question? Question { get; set; }
    public Guid? SelectedOptionId { get; set; }
    public QuestionOption? SelectedOption { get; set; }
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}

public class ExamActivityLog
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ExamAttemptId { get; set; }
    public ExamAttempt? ExamAttempt { get; set; }
    public Guid StudentId { get; set; }
    public AppUser? Student { get; set; }
    public string EventType { get; set; } = string.Empty;
    public string? Details { get; set; }
    public DateTime OccurredAtUtc { get; set; } = DateTime.UtcNow;
}

public class ExamResult
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ExamAttemptId { get; set; }
    public ExamAttempt? ExamAttempt { get; set; }
    public Guid ExamId { get; set; }
    public Guid StudentId { get; set; }
    public decimal Score { get; set; }
    public decimal TotalMarks { get; set; }
    public decimal Percentage { get; set; }
    public bool Passed { get; set; }
    public bool IsPublished { get; set; } = false;
    public DateTime GeneratedAtUtc { get; set; } = DateTime.UtcNow;
}
