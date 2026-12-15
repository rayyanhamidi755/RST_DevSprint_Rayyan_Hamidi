using ExamSphere.Api.Data;
using ExamSphere.Api.DTOs;
using ExamSphere.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Services;

public sealed class AttemptService(AppDbContext db, EvaluationService evaluator)
{
    private static readonly HashSet<string> AllowedEvents = new(StringComparer.OrdinalIgnoreCase)
    {
        "tab-hidden",
        "window-blur",
        "fullscreen-exit",
        "copy",
        "paste",
        "context-menu"
    };

    public async Task<List<ExamDto>> GetMyExamsAsync(Guid studentId)
    {
        var now = DateTime.UtcNow;

        var rows = await db.Examinations
            .AsNoTracking()
            .Include(x => x.Subject)
            .Include(x => x.ExamQuestions)
            .Include(x => x.Assignments)
            .Where(x =>
                x.IsPublished &&
                x.Assignments.Any(a => a.StudentId == studentId))
            .OrderBy(x => x.StartsAtUtc)
            .ToListAsync();

        var attempts = await db.ExamAttempts
            .AsNoTracking()
            .Where(x => x.StudentId == studentId)
            .ToDictionaryAsync(x => x.ExamId, x => x.Status);

        return rows.Select(x => new ExamDto(
            x.Id,
            x.Title,
            x.Description,
            x.Subject!.Name,
            x.SubjectId,
            x.StartsAtUtc,
            x.EndsAtUtc,
            x.DurationMinutes,
            x.TotalMarks,
            x.PassingMarks,
            x.IsPublished,
            x.ExamQuestions.Count,
            0, // Do not disclose how many other students are assigned.
            now < x.StartsAtUtc
                ? "Upcoming"
                : now >= x.EndsAtUtc
                    ? "Completed"
                    : attempts.ContainsKey(x.Id)
                        ? attempts[x.Id]
                        : "Available",

            // Students do not need internal question or peer-assignment IDs.
            [],
            []

        )).ToList();
    }

    public async Task<AttemptDto> StartAsync(Guid examId, Guid studentId)
    {
        var now = DateTime.UtcNow;

        var exam = await db.Examinations
            .Include(x => x.Assignments)
            .Include(x => x.ExamQuestions)
                .ThenInclude(x => x.Question)
                    .ThenInclude(x => x!.Options)
            .SingleOrDefaultAsync(x => x.Id == examId && x.IsPublished)
            ?? throw new KeyNotFoundException("Published examination not found.");

        if (!exam.Assignments.Any(x => x.StudentId == studentId))
            throw new UnauthorizedAccessException("This examination is not assigned to you.");

        if (now < exam.StartsAtUtc)
            throw new InvalidOperationException("This examination has not started yet.");

        if (now >= exam.EndsAtUtc)
            throw new InvalidOperationException("The examination window has ended.");

        var existing = await db.ExamAttempts
            .Where(x => x.ExamId == examId && x.StudentId == studentId)
            .OrderByDescending(x => x.StartedAtUtc)
            .FirstOrDefaultAsync();

        if (existing is not null)
        {
            if (existing.Status == AttemptStatuses.InProgress &&
                existing.DeadlineAtUtc > now)
            {
                return await GetAttemptAsync(existing.Id, studentId);
            }

            if (existing.Status == AttemptStatuses.InProgress)
                await evaluator.FinalizeAsync(existing.Id, true);

            throw new InvalidOperationException(
                "You have already used your attempt for this examination.");
        }

        var deadline = exam.DurationMinutes.HasValue
            ? new[] {
                now.AddMinutes(exam.DurationMinutes.Value),
                exam.EndsAtUtc
            }.Min()
            : exam.EndsAtUtc;

        var attempt = new ExamAttempt
        {
            ExamId = exam.Id,
            StudentId = studentId,
            StartedAtUtc = now,
            DeadlineAtUtc = deadline
        };

        db.ExamAttempts.Add(attempt);

        await db.SaveChangesAsync();

        return await GetAttemptAsync(attempt.Id, studentId);
    }

    public async Task<AttemptDto> GetAttemptAsync(Guid attemptId, Guid studentId)
    {
        var attempt = await db.ExamAttempts
            .Include(x => x.Exam)
                .ThenInclude(x => x!.ExamQuestions)
                    .ThenInclude(x => x.Question)
                        .ThenInclude(x => x!.Options)
            .Include(x => x.Answers)
            .SingleOrDefaultAsync(x =>
                x.Id == attemptId &&
                x.StudentId == studentId)
            ?? throw new KeyNotFoundException("Attempt not found.");

        if (attempt.Status == AttemptStatuses.InProgress &&
            DateTime.UtcNow >= attempt.DeadlineAtUtc)
        {
            await evaluator.FinalizeAsync(attempt.Id, true);
            attempt.Status = AttemptStatuses.AutoSubmitted;
        }

        var answerMap = attempt.Answers.ToDictionary(
            x => x.QuestionId,
            x => x.SelectedOptionId
        );

        var questions = attempt.Exam!.ExamQuestions
            .OrderBy(x => x.SortOrder)
            .Select(x => new StudentQuestionDto(
                x.Question!.Id,
                x.Question.Text,
                x.Question.Difficulty,
                x.Question.Marks,
                x.Question.Options
                    .Select(o => new StudentOptionDto(o.Id, o.Text))
                    .ToList(),
                answerMap.GetValueOrDefault(x.Question.Id)
            ))
            .ToList();

        return new AttemptDto(
            attempt.Id,
            attempt.ExamId,
            attempt.Exam.Title,
            attempt.StartedAtUtc,
            attempt.DeadlineAtUtc,
            DateTime.UtcNow,
            attempt.Status,
            questions,
            answerMap.Count(x => x.Value.HasValue),
            questions.Count
        );
    }

    public async Task SaveAnswerAsync(
        Guid attemptId,
        Guid studentId,
        SaveAnswerRequest request)
    {
        var attempt = await db.ExamAttempts
            .Include(x => x.Exam)
                .ThenInclude(x => x!.ExamQuestions)
            .Include(x => x.Answers)
            .SingleOrDefaultAsync(x =>
                x.Id == attemptId &&
                x.StudentId == studentId)
            ?? throw new KeyNotFoundException("Attempt not found.");

        if (attempt.Status != AttemptStatuses.InProgress)
            throw new InvalidOperationException(
                "This attempt has already been finalized.");

        if (DateTime.UtcNow >= attempt.DeadlineAtUtc ||
            DateTime.UtcNow >= attempt.Exam!.EndsAtUtc)
        {
            await evaluator.FinalizeAsync(attempt.Id, true);

            throw new InvalidOperationException(
                "The examination deadline has passed. Your attempt has been finalized.");
        }

        if (!attempt.Exam.ExamQuestions.Any(
            x => x.QuestionId == request.QuestionId))
        {
            throw new InvalidOperationException(
                "Question does not belong to this examination.");
        }

        if (request.SelectedOptionId.HasValue &&
            !await db.QuestionOptions.AnyAsync(x =>
                x.Id == request.SelectedOptionId &&
                x.QuestionId == request.QuestionId))
        {
            throw new InvalidOperationException(
                "Selected option does not belong to this question.");
        }

        var answer = attempt.Answers.SingleOrDefault(
            x => x.QuestionId == request.QuestionId);

        if (answer is null)
        {
            answer = new StudentAnswer
            {
                ExamAttemptId = attempt.Id,
                QuestionId = request.QuestionId
            };

            db.StudentAnswers.Add(answer);
        }

        answer.SelectedOptionId = request.SelectedOptionId;
        answer.UpdatedAtUtc = DateTime.UtcNow;

        await db.SaveChangesAsync();
    }

    public async Task<SubmissionReceiptDto> SubmitAsync(
        Guid attemptId,
        Guid studentId)
    {
        var attempt = await db.ExamAttempts
            .SingleOrDefaultAsync(x =>
                x.Id == attemptId &&
                x.StudentId == studentId)
            ?? throw new KeyNotFoundException("Attempt not found.");

        if (attempt.Status != AttemptStatuses.InProgress)
        {
            return new SubmissionReceiptDto(
                attempt.Id,
                attempt.Status,
                "This attempt has already been finalized. Your result will appear here after the examiner publishes it.");
        }

        var automatic = DateTime.UtcNow >= attempt.DeadlineAtUtc;
        await evaluator.FinalizeAsync(attemptId, automatic);

        return new SubmissionReceiptDto(
            attempt.Id,
            automatic ? AttemptStatuses.AutoSubmitted : AttemptStatuses.Submitted,
            "Your submission has been recorded. Your result will appear here after the examiner publishes it.");
    }

    public async Task RecordEventAsync(
        Guid attemptId,
        Guid studentId,
        ActivityEventRequest request)
    {
        if (!AllowedEvents.Contains(request.EventType))
            throw new InvalidOperationException(
                "Unsupported activity event.");

        var attempt = await db.ExamAttempts
            .SingleOrDefaultAsync(x =>
                x.Id == attemptId &&
                x.StudentId == studentId)
            ?? throw new KeyNotFoundException("Attempt not found.");

        if (attempt.Status != AttemptStatuses.InProgress ||
            DateTime.UtcNow >= attempt.DeadlineAtUtc)
            return;

        // Prevent a client from exhausting storage by flooding monitoring events.
        const int maxEventsPerAttempt = 300;
        var existingEventCount = await db.ExamActivityLogs.CountAsync(x => x.ExamAttemptId == attempt.Id);
        if (existingEventCount >= maxEventsPerAttempt)
            throw new InvalidOperationException("The activity event limit for this attempt has been reached.");

        db.ExamActivityLogs.Add(new ExamActivityLog
        {
            ExamAttemptId = attempt.Id,
            StudentId = studentId,
            EventType = request.EventType.ToLowerInvariant(),
            Details = string.IsNullOrWhiteSpace(request.Details)
                ? null
                : request.Details[
                    ..Math.Min(request.Details.Length, 300)
                ],
            OccurredAtUtc = DateTime.UtcNow
        });

        await db.SaveChangesAsync();
    }
}