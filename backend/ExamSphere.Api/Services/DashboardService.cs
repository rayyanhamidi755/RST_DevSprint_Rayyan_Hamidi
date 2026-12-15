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
        var exams = db.Examinations.AsNoTracking().AsQueryable();

        // Examiners only receive data for examinations they created.
        if (role == Roles.Examiner)
            exams = exams.Where(x => x.CreatedById == userId);

        var examIds = await exams.Select(x => x.Id).ToListAsync();
        var attempts = db.ExamAttempts.AsNoTracking().Where(x => examIds.Contains(x.ExamId));
        var results = db.ExamResults.AsNoTracking().Where(x => examIds.Contains(x.ExamId));
        var activity = db.ExamActivityLogs.AsNoTracking()
            .Where(x => examIds.Contains(x.ExamAttempt!.ExamId));

        var totalStudents = role == Roles.Administrator
            ? await db.Users.CountAsync(x => x.Role == Roles.Student && x.IsActive)
            : await db.ExamAssignments
                .Where(x => examIds.Contains(x.ExamId) && x.Student!.IsActive)
                .Select(x => x.StudentId)
                .Distinct()
                .CountAsync();

        // This aggregate is safe to show on both management dashboards; no user details are exposed.
        var totalExaminers = await db.Users.CountAsync(
            x => x.Role == Roles.Examiner && x.IsActive);

        var publishedExams = exams.Where(x => x.IsPublished);
        var upcomingExams = await publishedExams.CountAsync(x => x.StartsAtUtc > now);
        var activeExams = await publishedExams.CountAsync(
            x => x.StartsAtUtc <= now && x.EndsAtUtc > now);
        var completedExams = await publishedExams.CountAsync(x => x.EndsAtUtc <= now);

        var totalAttempts = await attempts.CountAsync();
        var totalResults = await results.CountAsync();
        var passedResults = await results.CountAsync(x => x.Passed);
        var failedResults = totalResults - passedResults;
        var averageScore = await results
            .Select(x => (decimal?)x.Percentage)
            .AverageAsync() ?? 0m;

        var flaggedEvents = await activity.CountAsync();
        var tabSwitchEvents = await activity.CountAsync(x => x.EventType == "tab-hidden");
        var windowBlurEvents = await activity.CountAsync(x => x.EventType == "window-blur");
        var fullscreenExitEvents = await activity.CountAsync(x => x.EventType == "fullscreen-exit");
        var copyPasteEvents = await activity.CountAsync(x =>
            x.EventType == "copy" || x.EventType == "paste" || x.EventType == "context-menu");

        var participation = await exams
            .OrderByDescending(x => x.CreatedAtUtc)
            .Take(10)
            .Select(x => new ExamParticipationDto(
                x.Id,
                x.Title,
                x.Assignments.Select(a => a.StudentId).Distinct().Count(),
                db.ExamAttempts.Where(a => a.ExamId == x.Id)
                    .Select(a => a.StudentId).Distinct().Count(),
                db.ExamAttempts.Count(a => a.ExamId == x.Id && a.Status != AttemptStatuses.InProgress)))
            .ToListAsync();

        var recentActivity = await activity
            .OrderByDescending(x => x.OccurredAtUtc)
            .Take(8)
            .Select(x => new ActivityDto(
                x.Id,
                x.ExamAttemptId,
                x.StudentId,
                x.Student!.FullName,
                x.ExamAttempt!.Exam!.Title,
                x.EventType,
                x.Details,
                x.OccurredAtUtc))
            .ToListAsync();

        return new OverviewDto(
            totalStudents,
            totalExaminers,
            examIds.Count,
            upcomingExams,
            activeExams,
            completedExams,
            totalAttempts,
            flaggedEvents,
            totalResults,
            passedResults,
            failedResults,
            Math.Round(averageScore, 2),
            tabSwitchEvents,
            windowBlurEvents,
            fullscreenExitEvents,
            copyPasteEvents,
            participation,
            recentActivity);
    }

    public async Task<List<ResultDto>> GetMyResultsAsync(Guid userId, string role)
    {
        var query = db.ExamResults.AsNoTracking()
            .Include(x => x.ExamAttempt).ThenInclude(x => x!.Exam)
            .Include(x => x.ExamAttempt).ThenInclude(x => x!.Student)
            .AsQueryable();

        if (role == Roles.Student)
        {
            // Students must never receive unpublished scores through this endpoint.
            query = query.Where(x => x.StudentId == userId && x.IsPublished);
        }
        else if (role == Roles.Examiner)
        {
            query = query.Where(x => x.ExamAttempt!.Exam!.CreatedById == userId);
        }

        return await query.OrderByDescending(x => x.GeneratedAtUtc).Select(x => new ResultDto(
            x.Id,
            x.ExamId,
            x.ExamAttempt!.Exam!.Title,
            x.StudentId,
            x.ExamAttempt.Student!.FullName,
            x.Score,
            x.TotalMarks,
            x.Percentage,
            x.Passed,
            x.IsPublished,
            x.GeneratedAtUtc)).ToListAsync();
    }

    public async Task<List<ActivityDto>> GetActivityAsync(Guid? examId, Guid userId, string role)
    {
        var query = db.ExamActivityLogs.AsNoTracking()
            .Include(x => x.Student)
            .Include(x => x.ExamAttempt).ThenInclude(x => x!.Exam)
            .AsQueryable();

        if (examId.HasValue)
            query = query.Where(x => x.ExamAttempt!.ExamId == examId.Value);
        if (role == Roles.Examiner)
            query = query.Where(x => x.ExamAttempt!.Exam!.CreatedById == userId);

        return await query.OrderByDescending(x => x.OccurredAtUtc).Take(250).Select(x => new ActivityDto(
            x.Id,
            x.ExamAttemptId,
            x.StudentId,
            x.Student!.FullName,
            x.ExamAttempt!.Exam!.Title,
            x.EventType,
            x.Details,
            x.OccurredAtUtc)).ToListAsync();
    }
}
