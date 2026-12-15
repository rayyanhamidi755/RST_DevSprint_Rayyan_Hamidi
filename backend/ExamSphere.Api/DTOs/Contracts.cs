using System.ComponentModel.DataAnnotations;

namespace ExamSphere.Api.DTOs;

public record LoginRequest(
    [Required, EmailAddress, MaxLength(255)] string Email,
    [Required, MaxLength(128)] string Password);
public record UserSummaryDto(Guid Id, string FullName, string Email, string Role, bool IsActive);
public record LoginResponse(string Token, DateTime ExpiresAtUtc, UserSummaryDto User);
public record CreateUserRequest(
    [Required, MinLength(2), MaxLength(120)] string FullName,
    [Required, EmailAddress, MaxLength(255)] string Email,
    [Required, MinLength(12), MaxLength(128)] string Password,
    [Required] string Role);
public record CreateSubjectRequest([Required, MaxLength(120)] string Name, [Required, MaxLength(24)] string Code, [MaxLength(500)] string? Description);
public record UpdateUserStatusRequest(bool IsActive);
public record UpdateUserRequest(
    [Required, MinLength(2), MaxLength(120)] string FullName,
    [Required, EmailAddress, MaxLength(255)] string Email,
    [Required, MaxLength(30)] string Role);
public record SubjectDto(Guid Id, string Name, string Code, string? Description, bool IsActive);
public record OptionInput([Required, MaxLength(500)] string Text, bool IsCorrect);
public record CreateQuestionRequest(
    [Required] Guid SubjectId,
    [Required, MinLength(10), MaxLength(2000)] string Text,
    [Required, MaxLength(10)] string Difficulty,
    [Range(typeof(decimal), "0.5", "100")] decimal Marks,
    [Required] List<OptionInput> Options);
public record QuestionOptionDto(Guid Id, string Text, bool? IsCorrect);
public record QuestionDto(Guid Id, Guid SubjectId, string SubjectName, string Text, string Difficulty, decimal Marks, IReadOnlyList<QuestionOptionDto> Options);
public record CreateExamRequest(
    [Required, MinLength(3), MaxLength(160)] string Title,
    [MaxLength(2000)] string? Description,
    [Required] Guid SubjectId,
    [Required, MinLength(1), MaxLength(500)] List<Guid> QuestionIds,
    [Required, MaxLength(5000)] List<Guid> StudentIds,
    DateTimeOffset StartsAtUtc,
    DateTimeOffset EndsAtUtc,
    int? DurationMinutes,
    decimal PassingMarks,
    bool IsPublished = true);
public record ExamDto(
    Guid Id,
    string Title,
    string Description,
    string SubjectName,
    Guid SubjectId,
    DateTime StartsAtUtc,
    DateTime EndsAtUtc,
    int? DurationMinutes,
    decimal TotalMarks,
    decimal PassingMarks,
    bool IsPublished,
    int QuestionCount,
    int AssignedStudentCount,
    string? Status,
    List<Guid> QuestionIds,
    List<Guid> StudentIds
);
public record AssignStudentsRequest([Required, MaxLength(5000)] List<Guid> StudentIds);
public record PublishExamRequest(bool IsPublished);
public record StudentOptionDto(Guid Id, string Text);
public record StudentQuestionDto(Guid Id, string Text, string Difficulty, decimal Marks, IReadOnlyList<StudentOptionDto> Options, Guid? SelectedOptionId);
public record AttemptDto(Guid Id, Guid ExamId, string ExamTitle, DateTime StartedAtUtc, DateTime DeadlineAtUtc, DateTime ServerTimeUtc, string Status,
    IReadOnlyList<StudentQuestionDto> Questions, int AnsweredCount, int TotalQuestions);
public record SaveAnswerRequest(Guid QuestionId, Guid? SelectedOptionId);
public record ActivityEventRequest([Required, MaxLength(40)] string EventType, [MaxLength(300)] string? Details);
public record ResultDto(Guid Id, Guid ExamId, string ExamTitle, Guid StudentId, string StudentName, decimal Score,
    decimal TotalMarks, decimal Percentage, bool Passed, bool IsPublished, DateTime GeneratedAtUtc);
public record PublishExamResultsRequest(bool IsPublished);
public record ResultPublicationResponseDto(Guid ExamId, bool IsPublished, int UpdatedResults);
public record SubmissionReceiptDto(Guid AttemptId, string Status, string Message);
public record ExamParticipationDto(Guid ExamId, string ExamTitle, int AssignedStudents, int AttemptedStudents, int CompletedAttempts);
public record OverviewDto(
    int TotalStudents,
    int TotalExaminers,
    int TotalExams,
    int UpcomingExams,
    int ActiveExams,
    int CompletedExams,
    int TotalAttempts,
    int FlaggedEvents,
    int TotalResults,
    int PassedResults,
    int FailedResults,
    decimal AverageScore,
    int TabSwitchEvents,
    int WindowBlurEvents,
    int FullscreenExitEvents,
    int CopyPasteEvents,
    IReadOnlyList<ExamParticipationDto> ParticipationByExam,
    IReadOnlyList<ActivityDto> RecentActivity);
public record ActivityDto(Guid Id, Guid AttemptId, Guid StudentId, string StudentName, string ExamTitle, string EventType, string? Details, DateTime OccurredAtUtc);
public record CreateExamResultDto(Guid AttemptId, string Status, ResultDto? Result);
public record UpdateExamRequest(
    [Required, MinLength(3), MaxLength(160)] string Title,
    [MaxLength(2000)] string? Description,
    [Required] Guid SubjectId,
    [Required, MinLength(1), MaxLength(500)] List<Guid> QuestionIds,
    [Required, MaxLength(5000)] List<Guid> StudentIds,
    DateTimeOffset StartsAtUtc,
    DateTimeOffset EndsAtUtc,
    int? DurationMinutes,
    decimal PassingMarks,
    bool IsPublished = false
);