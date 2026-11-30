using Microsoft.EntityFrameworkCore;
using ExamSystem.Api.Models;

namespace ExamSystem.Api.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }

    public DbSet<User> Users { get; set; }
    public DbSet<SystemSettings> SystemSettings { get; set; }
    public DbSet<Terminology> Terminologies { get; set; }
    public DbSet<OrganizationUnit> OrganizationUnits { get; set; }
    public DbSet<Subject> Subjects { get; set; }
    public DbSet<Exam> Exams { get; set; }
    public DbSet<Question> Questions { get; set; }
    public DbSet<ExamAttempt> ExamAttempts { get; set; }
    public DbSet<Answer> Answers { get; set; }
    public DbSet<ExamMakeup> ExamMakeups { get; set; }

    /// <summary>
    /// Minden időpontot UTC-ként tárolunk. Az SQLite a DateTime.Kind-ot nem őrzi meg, ezért visszaolvasáskor
    /// UTC-nek jelöljük – így a JSON-ban "Z" utótaggal megy ki, és a böngésző helyesen váltja helyi időre.
    /// </summary>
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
    }

    private sealed class UtcDateTimeConverter : Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateTime, DateTime>
    {
        public UtcDateTimeConverter()
            : base(
                v => v.Kind == DateTimeKind.Utc ? v : v.Kind == DateTimeKind.Local ? v.ToUniversalTime() : DateTime.SpecifyKind(v, DateTimeKind.Utc),
                v => DateTime.SpecifyKind(v, DateTimeKind.Utc))
        {
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>(b =>
        {
            b.HasIndex(u => u.Email).IsUnique();

            // Diák: egy elsődleges szervezeti egység
            b.HasOne(u => u.PrimaryOrganizationUnit)
                .WithMany()
                .HasForeignKey(u => u.PrimaryOrganizationUnitId)
                .OnDelete(DeleteBehavior.SetNull);

            // Tanár/admin: több szervezeti egység, és egy egységhez több tanár is tartozhat
            b.HasMany(u => u.OrganizationUnits)
                .WithMany()
                .UsingEntity(j => j.ToTable("UserOrganizationUnits"));

            b.HasMany(u => u.Subjects)
                .WithMany(s => s.Users)
                .UsingEntity(j => j.ToTable("UserSubjects"));
        });

        modelBuilder.Entity<OrganizationUnit>().HasIndex(o => o.Name).IsUnique();
        modelBuilder.Entity<Subject>().HasIndex(s => s.Name).IsUnique();
        modelBuilder.Entity<SystemSettings>().HasIndex(s => s.Key).IsUnique();
        modelBuilder.Entity<Terminology>().HasIndex(t => new { t.EnvId, t.Key }).IsUnique();

        modelBuilder.Entity<Exam>(b =>
        {
            // Felhasználó, tantárgy vagy egység törlése ne vigye magával a vizsgákat és az eredményeket
            b.HasOne(e => e.Creator).WithMany(u => u.CreatedExams)
                .HasForeignKey(e => e.CreatorId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(e => e.Subject).WithMany()
                .HasForeignKey(e => e.SubjectId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(e => e.OrganizationUnit).WithMany()
                .HasForeignKey(e => e.OrganizationUnitId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ExamAttempt>(b =>
        {
            // Egy diák egy vizsgát egyszer írhat meg
            b.HasIndex(a => new { a.ExamId, a.StudentId }).IsUnique();
            b.HasOne(a => a.Student).WithMany(u => u.ExamAttempts)
                .HasForeignKey(a => a.StudentId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ExamMakeup>(b =>
        {
            b.HasIndex(m => new { m.ExamId, m.StudentId }).IsUnique();
            b.HasOne(m => m.Exam).WithMany().HasForeignKey(m => m.ExamId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne(m => m.Student).WithMany().HasForeignKey(m => m.StudentId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Answer>(b =>
        {
            // Kérdésenként egy válasz kitöltésenként
            b.HasIndex(a => new { a.ExamAttemptId, a.QuestionId }).IsUnique();
        });
    }
}
