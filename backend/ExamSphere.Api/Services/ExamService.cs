using ExamSphere.Api.Data;
using ExamSphere.Api.DTOs;
using ExamSphere.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Services;

public sealed class ExamService(AppDbContext db)
{
    public async Task<ExamDto> CreateAsync(Guid creatorId, CreateExamRequest request)
    {
        ValidateSchedule(request.StartsAtUtc, request.EndsAtUtc, request.DurationMinutes);

        if (string.IsNullOrWhiteSpace(request.Title))
            throw new InvalidOperationException("An examination title is required.");

        var questionIds = request.QuestionIds?.Distinct().ToList() ?? [];
        if (questionIds.Count == 0)
            throw new InvalidOperationException("Select at least one question.");
        if (questionIds.Count != request.QuestionIds.Count)
            throw new InvalidOperationException("Duplicate questions are not allowed.");

        var subject = await db.Subjects.SingleOrDefaultAsync(
            x => x.Id == request.SubjectId && x.IsActive)
            ?? throw new KeyNotFoundException("Subject not found.");

        var questions = await db.Questions
            .Where(x => questionIds.Contains(x.Id) && x.SubjectId == subject.Id)
            .ToListAsync();

        if (questions.Count != questionIds.Count)
            throw new InvalidOperationException(
                "Every selected question must belong to the chosen subject.");

        var totalMarks = questions.Sum(x => x.Marks);
        ValidatePassingMarks(request.PassingMarks, totalMarks);

        var studentIds = request.StudentIds?.Distinct().ToList() ?? [];
        await ValidateStudentsAsync(studentIds);

        var exam = new Examination
        {
            Title = request.Title.Trim(),
            Description = request.Description?.Trim() ?? string.Empty,
            SubjectId = subject.Id,
            CreatedById = creatorId,
            StartsAtUtc = request.StartsAtUtc.UtcDateTime,
            EndsAtUtc = request.EndsAtUtc.UtcDateTime,
            DurationMinutes = request.DurationMinutes,
            TotalMarks = totalMarks,
            PassingMarks = request.PassingMarks,
            IsPublished = request.IsPublished
        };

        for (var index = 0; index < questionIds.Count; index++)
        {
            exam.ExamQuestions.Add(new ExamQuestion
            {
                Exam = exam,
                QuestionId = questionIds[index],
                SortOrder = index + 1
            });
        }

        foreach (var studentId in studentIds)
        {
            exam.Assignments.Add(new ExamAssignment
            {
                Exam = exam,
                StudentId = studentId
            });
        }

        db.Examinations.Add(exam);
        await db.SaveChangesAsync();

        return Map(exam, subject.Name, GetStatus(exam, DateTime.UtcNow));
    }

    public async Task<List<ExamDto>> GetExamsAsync(Guid userId, string role)
    {
        var query = db.Examinations
            .AsNoTracking()
            .Include(x => x.Subject)
            .Include(x => x.ExamQuestions)
            .Include(x => x.Assignments)
            .AsQueryable();

        if (role == Roles.Student)
        {
            query = query.Where(x =>
                x.IsPublished && x.Assignments.Any(a => a.StudentId == userId));
        }
        else if (role == Roles.Examiner)
        {
            query = query.Where(x => x.CreatedById == userId);
        }

        var exams = await query
            .OrderByDescending(x => x.CreatedAtUtc)
            .ToListAsync();

        var now = DateTime.UtcNow;
        return exams
            .Select(x => Map(x, x.Subject?.Name ?? "Unknown", GetStatus(x, now)))
            .ToList();
    }

    public async Task<ExamDto?> GetExamAsync(Guid examId, Guid userId, string role)
    {
        var exam = await db.Examinations
            .AsNoTracking()
            .Include(x => x.Subject)
            .Include(x => x.ExamQuestions)
            .Include(x => x.Assignments)
            .SingleOrDefaultAsync(x => x.Id == examId);

        if (exam is null)
            return null;

        if (role == Roles.Student &&
            (!exam.IsPublished || !exam.Assignments.Any(x => x.StudentId == userId)))
        {
            return null;
        }

        if (role == Roles.Examiner && exam.CreatedById != userId)
            return null;

        var dto = Map(
            exam,
            exam.Subject?.Name ?? "Unknown",
            GetStatus(exam, DateTime.UtcNow));

        // Student clients do not need internal question IDs or peer assignment IDs.
        // Never disclose the IDs of other students assigned to the same examination.
        return role == Roles.Student
            ? dto with { QuestionIds = [], StudentIds = [], AssignedStudentCount = 0 }
            : dto;
    }

    public async Task<ExamDto> UpdateAsync(
        Guid examId,
        Guid actorId,
        string role,
        UpdateExamRequest request)
    {
        // Load the existing child rows as tracked entities. Reconcile them below
        // rather than deleting and replacing whole navigation collections.
        var exam = await db.Examinations
            .Include(x => x.ExamQuestions)
            .Include(x => x.Assignments)
            .SingleOrDefaultAsync(x => x.Id == examId)
            ?? throw new KeyNotFoundException("Examination not found.");

        EnsureCanManage(exam, actorId, role);

        // Once an attempt exists, changing questions/assignments would make the
        // student's historical attempt inconsistent with the examination.
        if (await db.ExamAttempts.AnyAsync(x => x.ExamId == examId))
        {
            throw new InvalidOperationException(
                "This examination cannot be edited because student attempts already exist.");
        }

        ValidateSchedule(request.StartsAtUtc, request.EndsAtUtc, request.DurationMinutes);

        if (string.IsNullOrWhiteSpace(request.Title))
            throw new InvalidOperationException("An examination title is required.");

        var questionIds = request.QuestionIds?.Distinct().ToList() ?? [];
        if (questionIds.Count == 0)
            throw new InvalidOperationException("Select at least one question.");
        if (questionIds.Count != request.QuestionIds.Count)
            throw new InvalidOperationException("Duplicate questions are not allowed.");

        var subject = await db.Subjects.SingleOrDefaultAsync(
            x => x.Id == request.SubjectId && x.IsActive)
            ?? throw new KeyNotFoundException("Subject not found.");

        var questions = await db.Questions
            .Where(x => questionIds.Contains(x.Id) && x.SubjectId == subject.Id)
            .ToListAsync();

        if (questions.Count != questionIds.Count)
        {
            throw new InvalidOperationException(
                "Every selected question must belong to the chosen subject.");
        }

        var totalMarks = questions.Sum(x => x.Marks);
        ValidatePassingMarks(request.PassingMarks, totalMarks);

        var studentIds = request.StudentIds?.Distinct().ToList() ?? [];
        await ValidateStudentsAsync(studentIds);

        // Update the examination's scalar fields.
        exam.Title = request.Title.Trim();
        exam.Description = request.Description?.Trim() ?? string.Empty;
        exam.SubjectId = subject.Id;
        exam.StartsAtUtc = request.StartsAtUtc.UtcDateTime;
        exam.EndsAtUtc = request.EndsAtUtc.UtcDateTime;
        exam.DurationMinutes = request.DurationMinutes;
        exam.TotalMarks = totalMarks;
        exam.PassingMarks = request.PassingMarks;
        exam.IsPublished = request.IsPublished;

        // Reconcile question links by QuestionId. Existing links that remain
        // selected are updated in place; only removed links are deleted and
        // only newly selected links are inserted.
        var existingQuestionLinks = exam.ExamQuestions
            .ToDictionary(x => x.QuestionId);
        var requestedQuestionSet = questionIds.ToHashSet();

        foreach (var link in existingQuestionLinks.Values
                     .Where(x => !requestedQuestionSet.Contains(x.QuestionId))
                     .ToList())
        {
            db.ExamQuestions.Remove(link);
        }

        for (var index = 0; index < questionIds.Count; index++)
        {
            var questionId = questionIds[index];
            if (existingQuestionLinks.TryGetValue(questionId, out var existingLink))
            {
                existingLink.SortOrder = index + 1;
            }
            else
            {
                exam.ExamQuestions.Add(new ExamQuestion
                {
                    Exam = exam,
                    ExamId = exam.Id,
                    QuestionId = questionId,
                    SortOrder = index + 1
                });
            }
        }

        // Reconcile assignments the same way. This avoids unnecessary DELETE
        // + INSERT operations for students who remain assigned.
        var existingAssignments = exam.Assignments
            .ToDictionary(x => x.StudentId);
        var requestedStudentSet = studentIds.ToHashSet();

        foreach (var assignment in existingAssignments.Values
                     .Where(x => !requestedStudentSet.Contains(x.StudentId))
                     .ToList())
        {
            db.ExamAssignments.Remove(assignment);
        }

        foreach (var studentId in studentIds)
        {
            if (!existingAssignments.ContainsKey(studentId))
            {
                exam.Assignments.Add(new ExamAssignment
                {
                    Exam = exam,
                    ExamId = exam.Id,
                    StudentId = studentId
                });
            }
        }

        await db.SaveChangesAsync();

        return Map(exam, subject.Name, GetStatus(exam, DateTime.UtcNow));
    }

    public async Task DeleteAsync(Guid examId, Guid actorId, string role)
    {
        var exam = await db.Examinations
            .SingleOrDefaultAsync(x => x.Id == examId)
            ?? throw new KeyNotFoundException("Examination not found.");

        EnsureCanManage(exam, actorId, role);

        if (exam.IsPublished)
        {
            throw new InvalidOperationException(
                "Unpublish the examination before deleting it.");
        }

        if (await db.ExamAttempts.AnyAsync(x => x.ExamId == examId))
        {
            throw new InvalidOperationException(
                "This examination cannot be deleted because student attempts exist.");
        }

        // ExamQuestions and ExamAssignments are configured with cascade delete.
        db.Examinations.Remove(exam);
        await db.SaveChangesAsync();
    }

    public async Task SetPublishedAsync(
        Guid examId,
        Guid actorId,
        string role,
        bool isPublished)
    {
        var exam = await db.Examinations
            .SingleOrDefaultAsync(x => x.Id == examId)
            ?? throw new KeyNotFoundException("Examination not found.");

        EnsureCanManage(exam, actorId, role);

        if (isPublished &&
            !await db.ExamQuestions.AnyAsync(x => x.ExamId == examId))
        {
            throw new InvalidOperationException(
                "Add at least one question before publishing the examination.");
        }

        exam.IsPublished = isPublished;
        await db.SaveChangesAsync();
    }

    public async Task AssignAsync(
        Guid examId,
        Guid actorId,
        string role,
        List<Guid> studentIds)
    {
        var exam = await db.Examinations
            .Include(x => x.Assignments)
            .SingleOrDefaultAsync(x => x.Id == examId)
            ?? throw new KeyNotFoundException("Examination not found.");

        EnsureCanManage(exam, actorId, role);

        var distinctIds = studentIds.Distinct().ToList();
        await ValidateStudentsAsync(distinctIds);

        var existingIds = exam.Assignments
            .Select(x => x.StudentId)
            .ToHashSet();

        foreach (var studentId in distinctIds.Where(x => !existingIds.Contains(x)))
        {
            exam.Assignments.Add(new ExamAssignment
            {
                Exam = exam,
                ExamId = exam.Id,
                StudentId = studentId
            });
        }

        await db.SaveChangesAsync();
    }

    private async Task ValidateStudentsAsync(List<Guid> studentIds)
    {
        if (studentIds.Count == 0)
            return;

        var validIds = await db.Users
            .Where(x =>
                studentIds.Contains(x.Id) &&
                x.Role == Roles.Student &&
                x.IsActive)
            .Select(x => x.Id)
            .ToListAsync();

        if (validIds.Count != studentIds.Count)
        {
            throw new InvalidOperationException(
                "One or more assigned users are not active students.");
        }
    }

    private static void ValidateSchedule(
        DateTimeOffset startsAtUtc,
        DateTimeOffset endsAtUtc,
        int? durationMinutes)
    {
        if (startsAtUtc == default || endsAtUtc == default)
        {
            throw new InvalidOperationException(
                "Scheduled start and end timestamps are required.");
        }

        if (endsAtUtc <= startsAtUtc)
        {
            throw new InvalidOperationException(
                "The examination end time must be after its start time.");
        }

        if (durationMinutes is <= 0 or > 300)
        {
            throw new InvalidOperationException(
                "Duration must be between 1 and 300 minutes.");
        }
    }

    private static void ValidatePassingMarks(decimal passingMarks, decimal totalMarks)
    {
        if (passingMarks < 0 || passingMarks > totalMarks)
        {
            throw new InvalidOperationException(
                "Passing marks must be between zero and the total marks.");
        }
    }

    private static void EnsureCanManage(
        Examination exam,
        Guid actorId,
        string role)
    {
        if (role != Roles.Administrator && exam.CreatedById != actorId)
        {
            throw new UnauthorizedAccessException(
                "You cannot manage this examination.");
        }
    }

    private static string GetStatus(Examination exam, DateTime now)
    {
        if (!exam.IsPublished)
            return "Draft";
        if (now < exam.StartsAtUtc)
            return "Upcoming";
        if (now >= exam.EndsAtUtc)
            return "Completed";
        return "Active";
    }

    private static ExamDto Map(
        Examination exam,
        string subjectName,
        string status) => new(
            exam.Id,
            exam.Title,
            exam.Description,
            subjectName,
            exam.SubjectId,
            exam.StartsAtUtc,
            exam.EndsAtUtc,
            exam.DurationMinutes,
            exam.TotalMarks,
            exam.PassingMarks,
            exam.IsPublished,
            exam.ExamQuestions.Count,
            exam.Assignments.Count,
            status,
            exam.ExamQuestions.Select(x => x.QuestionId).ToList(),
            exam.Assignments.Select(x => x.StudentId).ToList());
}
