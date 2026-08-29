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

}
