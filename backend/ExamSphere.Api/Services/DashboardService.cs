using ExamSphere.Api.Data;
using ExamSphere.Api.DTOs;
using ExamSphere.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Services;

public sealed class DashboardService(AppDbContext db)
{
    public async Task<OverviewDto> GetOverviewAsync(Guid userId, string role)
    {
        var now = DateTime.UtcNow;
        var exams = db.Examinations.AsQueryable();
        if (role == Roles.Examiner) exams = exams.Where(x => x.CreatedById == userId);
        if (role == Roles.Student) exams = exams.Where(x => x.Assignments.Any(a => a.StudentId == userId));
        var examIds = await exams.Select(x => x.Id).ToListAsync();
        var attempts = db.ExamAttempts.Where(x => examIds.Contains(x.ExamId));
        var results = db.ExamResults.Where(x => examIds.Contains(x.ExamId));
        var average = await results.Select(x => (decimal?)x.Percentage).AverageAsync() ?? 0;
        return new OverviewDto(
            role == Roles.Administrator ? await db.Users.CountAsync(x => x.Role == Roles.Student) : role == Roles.Examiner ? await db.Users.CountAsync(x => x.Role == Roles.Student) : 1,
            role == Roles.Administrator ? await db.Users.CountAsync(x => x.Role == Roles.Examiner) : 0,
            examIds.Count,
            await exams.CountAsync(x => x.IsPublished && x.StartsAtUtc <= now && x.EndsAtUtc > now),
            await exams.CountAsync(x => x.EndsAtUtc <= now),
            await attempts.CountAsync(),
            await db.ExamActivityLogs.CountAsync(x => examIds.Contains(x.ExamAttempt!.ExamId)),
            await results.CountAsync(),
            Math.Round(average, 2));
    }

    public async Task<List<ResultDto>> GetMyResultsAsync(Guid userId, string role)
    {
        var query = db.ExamResults.AsNoTracking().Include(x => x.ExamAttempt).ThenInclude(x => x!.Exam)
            .Include(x => x.ExamAttempt).ThenInclude(x => x!.Student).AsQueryable();
        if (role == Roles.Student) query = query.Where(x => x.StudentId == userId);
        else if (role == Roles.Examiner) query = query.Where(x => x.ExamAttempt!.Exam!.CreatedById == userId);
        return await query.OrderByDescending(x => x.GeneratedAtUtc).Select(x => new ResultDto(
            x.Id, x.ExamId, x.ExamAttempt!.Exam!.Title, x.StudentId, x.ExamAttempt.Student!.FullName,
            x.Score, x.TotalMarks, x.Percentage, x.Passed, x.GeneratedAtUtc)).ToListAsync();
    }

    public async Task<List<ActivityDto>> GetActivityAsync(Guid? examId, Guid userId, string role)
    {
        var query = db.ExamActivityLogs.AsNoTracking().Include(x => x.Student)
            .Include(x => x.ExamAttempt).ThenInclude(x => x!.Exam).AsQueryable();
        if (examId.HasValue) query = query.Where(x => x.ExamAttempt!.ExamId == examId.Value);
        if (role == Roles.Examiner) query = query.Where(x => x.ExamAttempt!.Exam!.CreatedById == userId);
        return await query.OrderByDescending(x => x.OccurredAtUtc).Take(250).Select(x => new ActivityDto(
            x.Id, x.ExamAttemptId, x.StudentId, x.Student!.FullName, x.ExamAttempt!.Exam!.Title,
            x.EventType, x.Details, x.OccurredAtUtc)).ToListAsync();
    }
}
