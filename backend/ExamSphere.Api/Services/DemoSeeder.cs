using ExamSphere.Api.Data;
using ExamSphere.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Services;

public static class DemoSeeder
{
    public static async Task SeedAsync(IServiceProvider services, IConfiguration configuration, ILogger logger)
    {
        if (!configuration.GetValue("Seed:Enabled", true)) return;
        var db = services.GetRequiredService<AppDbContext>();
        if (await db.Users.AnyAsync()) return;
        var passwordService = services.GetRequiredService<PasswordService>();
        var password = Environment.GetEnvironmentVariable("EXAMSPHERE_DEMO_PASSWORD")
            ?? configuration["Seed:DemoPassword"];
        if (string.IsNullOrWhiteSpace(password) || password.Length < 12)
            throw new InvalidOperationException(
                "Set Seed:DemoPassword in .NET User Secrets (at least 12 characters) before the first Development startup.");

        var admin = new AppUser { FullName = "System Administrator", Email = "admin@examsphere.local", Role = Roles.Administrator, PasswordHash = passwordService.Hash(password) };
        var examiner = new AppUser { FullName = "Demo Examiner", Email = "examiner@examsphere.local", Role = Roles.Examiner, PasswordHash = passwordService.Hash(password) };
        var student = new AppUser { FullName = "Demo Student", Email = "student@examsphere.local", Role = Roles.Student, PasswordHash = passwordService.Hash(password) };
        var subject = new Subject { Name = "Computer Science", Code = "CS101", Description = "Introductory computer science concepts" };
        var q1 = MakeQuestion(subject, "Which data structure follows the FIFO principle?", ["Stack", "Queue", "Tree", "Graph"], 1, 10, "Easy");
        var q2 = MakeQuestion(subject, "Which traversal uses a queue in a graph?", ["DFS", "BFS", "Inorder", "Postorder"], 1, 10, "Medium");
        var q3 = MakeQuestion(subject, "What is the average time complexity of binary search on a sorted array?", ["O(n)", "O(log n)", "O(n log n)", "O(1)"], 1, 10, "Easy");
        db.Users.AddRange(admin, examiner, student);
        db.Subjects.Add(subject);
        db.Questions.AddRange(q1, q2, q3);
        await db.SaveChangesAsync();

        var now = DateTime.UtcNow;
        var exam = new Examination
        {
            Title = "Data Structures Fundamentals", Description = "A sample examination seeded for the demo student.",
            SubjectId = subject.Id, CreatedById = examiner.Id, StartsAtUtc = now.AddMinutes(-10), EndsAtUtc = now.AddHours(3),
            DurationMinutes = 45, TotalMarks = 30, PassingMarks = 15, IsPublished = true,
            ExamQuestions = new List<ExamQuestion>
            {
                new() { QuestionId = q1.Id, SortOrder = 1 }, new() { QuestionId = q2.Id, SortOrder = 2 }, new() { QuestionId = q3.Id, SortOrder = 3 }
            },
            Assignments = new List<ExamAssignment> { new() { StudentId = student.Id } }
        };
        db.Examinations.Add(exam);
        await db.SaveChangesAsync();
        logger.LogInformation("ExamSphere demo data created. Demo accounts use the configured demo password.");
    }

    private static Question MakeQuestion(Subject subject, string text, string[] options, int correctIndex, decimal marks, string difficulty)
    {
        return new Question
        {
            SubjectId = subject.Id, Text = text, Difficulty = difficulty, Marks = marks,
            Options = options.Select((x, i) => new QuestionOption { Text = x, IsCorrect = i == correctIndex }).ToList()
        };
    }
}
