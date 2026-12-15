using ExamSphere.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<Subject> Subjects => Set<Subject>();
    public DbSet<Question> Questions => Set<Question>();
    public DbSet<QuestionOption> QuestionOptions => Set<QuestionOption>();
    public DbSet<Examination> Examinations => Set<Examination>();
    public DbSet<ExamQuestion> ExamQuestions => Set<ExamQuestion>();
    public DbSet<ExamAssignment> ExamAssignments => Set<ExamAssignment>();
    public DbSet<ExamAttempt> ExamAttempts => Set<ExamAttempt>();
    public DbSet<StudentAnswer> StudentAnswers => Set<StudentAnswer>();
    public DbSet<ExamActivityLog> ExamActivityLogs => Set<ExamActivityLog>();
    public DbSet<ExamResult> ExamResults => Set<ExamResult>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<AppUser>(e =>
        {
            e.HasIndex(x => x.Email).IsUnique();
            e.Property(x => x.Email).HasMaxLength(255).IsRequired();
            e.Property(x => x.FullName).HasMaxLength(120).IsRequired();
            e.Property(x => x.Role).HasMaxLength(30).IsRequired();
        });

        modelBuilder.Entity<Subject>(e =>
        {
            e.HasIndex(x => x.Code).IsUnique();
            e.Property(x => x.Code).HasMaxLength(24).IsRequired();
            e.Property(x => x.Name).HasMaxLength(120).IsRequired();
        });

        modelBuilder.Entity<Question>(e =>
        {
            e.Property(x => x.Marks).HasPrecision(8, 2);
            e.Property(x => x.Text).HasMaxLength(2000).IsRequired();
            e.HasOne(x => x.Subject).WithMany(x => x.Questions)
                .HasForeignKey(x => x.SubjectId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<QuestionOption>(e =>
        {
            e.Property(x => x.Text).HasMaxLength(500).IsRequired();
            e.HasOne(x => x.Question).WithMany(x => x.Options)
                .HasForeignKey(x => x.QuestionId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Examination>(e =>
        {
            e.Property(x => x.Title).HasMaxLength(160).IsRequired();
            e.Property(x => x.Description).HasMaxLength(2000);
            e.Property(x => x.TotalMarks).HasPrecision(8, 2);
            e.Property(x => x.PassingMarks).HasPrecision(8, 2);
            e.HasOne(x => x.Subject).WithMany().HasForeignKey(x => x.SubjectId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.CreatedBy).WithMany().HasForeignKey(x => x.CreatedById).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ExamQuestion>(e =>
        {
            e.HasIndex(x => new { x.ExamId, x.QuestionId }).IsUnique();
            e.HasOne(x => x.Exam).WithMany(x => x.ExamQuestions).HasForeignKey(x => x.ExamId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Question).WithMany().HasForeignKey(x => x.QuestionId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ExamAssignment>(e =>
        {
            e.HasIndex(x => new { x.ExamId, x.StudentId }).IsUnique();
            e.HasOne(x => x.Exam).WithMany(x => x.Assignments).HasForeignKey(x => x.ExamId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Student).WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ExamAttempt>(e =>
        {
            e.HasIndex(x => new { x.ExamId, x.StudentId }).IsUnique();
            e.HasOne(x => x.Exam).WithMany().HasForeignKey(x => x.ExamId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Student).WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<StudentAnswer>(e =>
        {
            e.HasIndex(x => new { x.ExamAttemptId, x.QuestionId }).IsUnique();
            e.HasOne(x => x.ExamAttempt).WithMany(x => x.Answers).HasForeignKey(x => x.ExamAttemptId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Question).WithMany().HasForeignKey(x => x.QuestionId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.SelectedOption).WithMany().HasForeignKey(x => x.SelectedOptionId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ExamActivityLog>(e =>
        {
            e.Property(x => x.EventType).HasMaxLength(40).IsRequired();
            e.Property(x => x.Details).HasMaxLength(300);
            e.HasIndex(x => new { x.ExamAttemptId, x.OccurredAtUtc });
            e.HasOne(x => x.ExamAttempt).WithMany(x => x.ActivityLogs).HasForeignKey(x => x.ExamAttemptId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Student).WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ExamResult>(e =>
        {
            e.HasIndex(x => x.ExamAttemptId).IsUnique();
            e.Property(x => x.Score).HasPrecision(8, 2);
            e.Property(x => x.TotalMarks).HasPrecision(8, 2);
            e.Property(x => x.Percentage).HasPrecision(6, 2);
            e.Property(x => x.IsPublished).HasDefaultValue(false);
            e.HasOne(x => x.ExamAttempt).WithOne(x => x.Result).HasForeignKey<ExamResult>(x => x.ExamAttemptId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}
