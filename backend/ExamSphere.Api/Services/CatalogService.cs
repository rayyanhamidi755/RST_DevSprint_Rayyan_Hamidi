using ExamSphere.Api.Data;
using ExamSphere.Api.DTOs;
using ExamSphere.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Services;

public sealed class CatalogService(AppDbContext db)
{
    public async Task<List<SubjectDto>> GetSubjectsAsync() => await db.Subjects.AsNoTracking()
        .Where(x => x.IsActive).OrderBy(x => x.Name)
        .Select(x => new SubjectDto(x.Id, x.Name, x.Code, x.Description, x.IsActive)).ToListAsync();

    public async Task<SubjectDto> CreateSubjectAsync(CreateSubjectRequest request)
    {
        var code = request.Code.Trim().ToUpperInvariant();
        if (await db.Subjects.AnyAsync(x => x.Code == code)) throw new InvalidOperationException("A subject with this code already exists.");
        var subject = new Subject { Name = request.Name.Trim(), Code = code, Description = request.Description?.Trim() };
        db.Subjects.Add(subject);
        await db.SaveChangesAsync();
        return new SubjectDto(subject.Id, subject.Name, subject.Code, subject.Description, subject.IsActive);
    }

    public async Task<List<QuestionDto>> GetQuestionsAsync(Guid? subjectId)
    {
        var query = db.Questions.AsNoTracking().Include(x => x.Subject).Include(x => x.Options).AsQueryable();
        if (subjectId.HasValue) query = query.Where(x => x.SubjectId == subjectId.Value);
        return await query.OrderByDescending(x => x.CreatedAtUtc).Select(x => new QuestionDto(
            x.Id, x.SubjectId, x.Subject!.Name, x.Text, x.Difficulty, x.Marks,
            x.Options.OrderBy(o => o.Id).Select(o => new QuestionOptionDto(o.Id, o.Text, o.IsCorrect)).ToList())).ToListAsync();
    }

    public async Task<QuestionDto> CreateQuestionAsync(CreateQuestionRequest request)
    {
        if (request.Options is null || request.Options.Count != 4) throw new InvalidOperationException("An MCQ must contain exactly four options.");
        if (request.Options.Count(x => x.IsCorrect) != 1) throw new InvalidOperationException("Exactly one option must be marked correct.");
        if (request.Marks <= 0 || request.Marks > 100) throw new InvalidOperationException("Marks must be between 0 and 100.");
        var difficulty = request.Difficulty.Trim();
        if (!new[] { "Easy", "Medium", "Hard" }.Contains(difficulty, StringComparer.OrdinalIgnoreCase))
            throw new InvalidOperationException("Difficulty must be Easy, Medium or Hard.");
        var subject = await db.Subjects.SingleOrDefaultAsync(x => x.Id == request.SubjectId && x.IsActive)
            ?? throw new KeyNotFoundException("Subject not found.");
        var question = new Question
        {
            SubjectId = subject.Id,
            Text = request.Text.Trim(),
            Difficulty = char.ToUpperInvariant(difficulty[0]) + difficulty[1..].ToLowerInvariant(),
            Marks = request.Marks,
            Options = request.Options.Select(x => new QuestionOption { Text = x.Text.Trim(), IsCorrect = x.IsCorrect }).ToList()
        };
        db.Questions.Add(question);
        await db.SaveChangesAsync();
        return new QuestionDto(question.Id, subject.Id, subject.Name, question.Text, question.Difficulty, question.Marks,
            question.Options.Select(o => new QuestionOptionDto(o.Id, o.Text, o.IsCorrect)).ToList());
    }


    public async Task<QuestionDto?> UpdateQuestionAsync(Guid id, CreateQuestionRequest request)
    {
        if (request.Options is null || request.Options.Count != 4) throw new InvalidOperationException("An MCQ must contain exactly four options.");
        if (request.Options.Count(x => x.IsCorrect) != 1) throw new InvalidOperationException("Exactly one option must be marked correct.");
        if (request.Marks <= 0 || request.Marks > 100) throw new InvalidOperationException("Marks must be between 0 and 100.");
        if (await db.ExamQuestions.AnyAsync(x => x.QuestionId == id))
            throw new InvalidOperationException("This question is already used by an examination and cannot be edited.");
        var question = await db.Questions.Include(x => x.Options).Include(x => x.Subject).SingleOrDefaultAsync(x => x.Id == id);
        if (question is null) return null;
        var subject = await db.Subjects.SingleOrDefaultAsync(x => x.Id == request.SubjectId && x.IsActive)
            ?? throw new KeyNotFoundException("Subject not found.");
        var difficulty = request.Difficulty.Trim();
        if (!new[] { "Easy", "Medium", "Hard" }.Contains(difficulty, StringComparer.OrdinalIgnoreCase))
            throw new InvalidOperationException("Difficulty must be Easy, Medium or Hard.");
        question.SubjectId = subject.Id;
        question.Text = request.Text.Trim();
        question.Marks = request.Marks;
        question.Difficulty = char.ToUpperInvariant(difficulty[0]) + difficulty[1..].ToLowerInvariant();
        // Keep existing option rows and update them in-place. This preserves their
        // IDs (which may be referenced by saved answers) and avoids delete/reinsert
        // races or unnecessary foreign-key changes.
        var existingOptions = question.Options.OrderBy(x => x.Id).ToList();
        if (existingOptions.Count != 4)
            throw new InvalidOperationException("The question does not have exactly four stored options and cannot be safely edited.");

        for (var index = 0; index < existingOptions.Count; index++)
        {
            existingOptions[index].Text = request.Options[index].Text.Trim();
            existingOptions[index].IsCorrect = request.Options[index].IsCorrect;
        }

        await db.SaveChangesAsync();
        return new QuestionDto(question.Id, subject.Id, subject.Name, question.Text, question.Difficulty, question.Marks,
            existingOptions.Select(o => new QuestionOptionDto(o.Id, o.Text, o.IsCorrect)).ToList());
    }

    public async Task<bool> DeleteQuestionAsync(Guid id)
    {
        if (await db.ExamQuestions.AnyAsync(x => x.QuestionId == id))
            throw new InvalidOperationException("This question is already used by an examination and cannot be deleted.");
        var question = await db.Questions.Include(x => x.Options).SingleOrDefaultAsync(x => x.Id == id);
        if (question is null) return false;
        db.Questions.Remove(question);
        await db.SaveChangesAsync();
        return true;
    }


    public async Task<SubjectDto?> UpdateSubjectAsync(Guid id, CreateSubjectRequest request)
    {
        var subject = await db.Subjects.FindAsync(id);
        if (subject is null) return null;
        var code = request.Code.Trim().ToUpperInvariant();
        if (await db.Subjects.AnyAsync(x => x.Id != id && x.Code == code)) throw new InvalidOperationException("A subject with this code already exists.");
        subject.Name = request.Name.Trim();
        subject.Code = code;
        subject.Description = request.Description?.Trim();
        await db.SaveChangesAsync();
        return new SubjectDto(subject.Id, subject.Name, subject.Code, subject.Description, subject.IsActive);
    }

    public async Task<bool> DeactivateSubjectAsync(Guid id)
    {
        var subject = await db.Subjects.FindAsync(id);
        if (subject is null) return false;
        subject.IsActive = false;
        await db.SaveChangesAsync();
        return true;
    }
}
