using ExamSphere.Api.Data;
using ExamSphere.Api.DTOs;
using ExamSphere.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Services;

public sealed class EvaluationService(AppDbContext db)
{
    public async Task<ResultDto?> FinalizeAsync(Guid attemptId, bool automatic)
    {
        var attempt = await db.ExamAttempts
            .Include(x => x.Exam).ThenInclude(x => x!.Subject)
            .Include(x => x.Exam).ThenInclude(x => x!.ExamQuestions).ThenInclude(x => x.Question).ThenInclude(x => x!.Options)
            .Include(x => x.Answers)
            .Include(x => x.Student)
            .SingleOrDefaultAsync(x => x.Id == attemptId);
        if (attempt is null) throw new KeyNotFoundException("Attempt not found.");
        if (attempt.Result is not null) return Map(attempt.Result, attempt.Exam!.Title, attempt.Student!.FullName);
        if (attempt.Status != AttemptStatuses.InProgress) return null;

        var answerMap = attempt.Answers.ToDictionary(x => x.QuestionId, x => x.SelectedOptionId);
        decimal score = 0;
        var total = attempt.Exam!.ExamQuestions.Sum(x => x.Question!.Marks);
        foreach (var examQuestion in attempt.Exam.ExamQuestions)
        {
            var question = examQuestion.Question!;
            if (answerMap.TryGetValue(question.Id, out var selectedId) && selectedId.HasValue &&
                question.Options.Any(o => o.Id == selectedId.Value && o.IsCorrect))
                score += question.Marks;
        }

        var percentage = total == 0 ? 0 : Math.Round(score * 100m / total, 2);
        attempt.Status = automatic ? AttemptStatuses.AutoSubmitted : AttemptStatuses.Submitted;
        attempt.SubmittedAtUtc = DateTime.UtcNow;
        var result = new ExamResult
        {
            ExamAttemptId = attempt.Id, ExamId = attempt.ExamId, StudentId = attempt.StudentId,
            Score = score, TotalMarks = total, Percentage = percentage,
            Passed = score >= attempt.Exam.PassingMarks, GeneratedAtUtc = DateTime.UtcNow
        };
        db.ExamResults.Add(result);
        await db.SaveChangesAsync();
        return Map(result, attempt.Exam.Title, attempt.Student!.FullName);
    }

    public static ResultDto Map(ExamResult x, string examTitle, string studentName) => new(
        x.Id, x.ExamId, examTitle, x.StudentId, studentName, x.Score, x.TotalMarks,
        x.Percentage, x.Passed, x.IsPublished, x.GeneratedAtUtc);
}
