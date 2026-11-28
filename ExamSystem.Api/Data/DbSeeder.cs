using System.Security.Cryptography;
using ExamSystem.Api.Models;
using ExamSystem.Api.Utils;
using Microsoft.EntityFrameworkCore;

namespace ExamSystem.Api.Data;

public static class DbSeeder
{
    /// <summary>
    /// Alapadatok (beállítások, terminológia, superadmin) mindig;
    /// demo adatok (osztályok, tantárgyak, tanár, diák, vizsga) csak ha Seed:DemoData = true.
    /// </summary>
    public static void Seed(AppDbContext db, IConfiguration config, IHostEnvironment env, ILogger logger)
    {
        SeedSystemData(db);
        SeedSuperAdmin(db, config, logger);

        if (config.GetValue<bool>("Seed:DemoData"))
            SeedDemoData(db, config["Seed:DemoPassword"] ?? "passw0rd");
    }

    private static void SeedSystemData(AppDbContext db)
    {
        if (!db.SystemSettings.Any())
        {
            db.SystemSettings.Add(new SystemSettings
            {
                Key = "Environment",
                Value = "1" // 1 = iskolai, 2 = vállalati
            });
        }

        if (!db.Terminologies.Any())
        {
            db.Terminologies.AddRange(
                new Terminology { EnvId = 1, Key = "Subject", Value = "Tantárgy" },
                new Terminology { EnvId = 1, Key = "OrganizationUnit", Value = "Osztály" },
                new Terminology { EnvId = 1, Key = "Teacher", Value = "Tanár" },
                new Terminology { EnvId = 1, Key = "Student", Value = "Diák" },
                new Terminology { EnvId = 2, Key = "Subject", Value = "Témakör" },
                new Terminology { EnvId = 2, Key = "OrganizationUnit", Value = "Részleg" },
                new Terminology { EnvId = 2, Key = "Teacher", Value = "Oktató" },
                new Terminology { EnvId = 2, Key = "Student", Value = "Tanuló" });
        }

        db.SaveChanges();
    }

    private static void SeedSuperAdmin(AppDbContext db, IConfiguration config, ILogger logger)
    {
        if (db.Users.Any(u => u.Role == Roles.SuperAdmin))
            return;

        var email = config["Seed:SuperAdminEmail"] ?? "superadmin@system.local";
        var password = config["Seed:SuperAdminPassword"];

        if (string.IsNullOrWhiteSpace(password) && config.GetValue<bool>("Seed:DemoData"))
            password = config["Seed:DemoPassword"] ?? "passw0rd";

        if (string.IsNullOrWhiteSpace(password))
        {
            // Könnyen begépelhető, félreolvasható karakterek (0/O, 1/l/I) nélkül
            const string alphabet = "abcdefghjkmnpqrstuvwxyzABCDEFGHJKLMNPQRSTUVWXYZ23456789";
            password = RandomNumberGenerator.GetString(alphabet, 14);

            logger.LogWarning("Superadmin létrehozva ({Email}) generált jelszóval – első belépés után változtasd meg!", email);
            Console.WriteLine();
            Console.WriteLine("  ╔══════════════════════════════════════════════════════════╗");
            Console.WriteLine("  ║  ELSŐ INDÍTÁS – superadmin fiók létrehozva               ║");
            Console.WriteLine($"  ║  Email:  {email,-48}║");
            Console.WriteLine($"  ║  Jelszó: {password,-48}║");
            Console.WriteLine("  ║  Jegyezd fel! Belépés után a jelszót megváltoztathatod.  ║");
            Console.WriteLine("  ╚══════════════════════════════════════════════════════════╝");
            Console.WriteLine();
        }

        db.Users.Add(new User
        {
            Name = "Superadmin",
            Email = EmailHelper.Normalize(email),
            Role = Roles.SuperAdmin,
            IsActive = true,
            PasswordHash = PasswordHelper.HashPassword(password)
        });
        db.SaveChanges();
    }

    private static void SeedDemoData(AppDbContext db, string demoPassword)
    {
        if (!db.OrganizationUnits.Any())
        {
            db.OrganizationUnits.AddRange(
                new OrganizationUnit { Name = "10.A" },
                new OrganizationUnit { Name = "11.B" },
                new OrganizationUnit { Name = "Informatika Tanszék" });
        }

        if (!db.Subjects.Any())
        {
            db.Subjects.AddRange(
                new Subject { Name = "Matematika" },
                new Subject { Name = "Informatika" },
                new Subject { Name = "Fizika" });
        }

        db.SaveChanges();

        var classOu = db.OrganizationUnits.First(ou => ou.Name == "10.A");
        var math = db.Subjects.First(s => s.Name == "Matematika");

        if (!db.Users.Any(u => u.Role == Roles.Teacher))
        {
            db.Users.Add(new User
            {
                Name = "Nagy Tímea",
                Email = "teacher@system.local",
                Role = Roles.Teacher,
                PasswordHash = PasswordHelper.HashPassword(demoPassword),
                OrganizationUnits = { classOu },
                Subjects = { math }
            });
        }

        if (!db.Users.Any(u => u.Role == Roles.Student))
        {
            db.Users.Add(new User
            {
                Name = "Kis Pista",
                Email = "student@system.local",
                Role = Roles.Student,
                PasswordHash = PasswordHelper.HashPassword(demoPassword),
                PrimaryOrganizationUnitId = classOu.Id,
                Subjects = { math }
            });
        }

        db.SaveChanges();

        if (db.Exams.Any())
            return;

        var teacher = db.Users.First(u => u.Role == Roles.Teacher);
        var now = DateTime.UtcNow;

        // Egy éppen futó vizsga, amit a demo diák még nem kezdett el
        var exam = new Exam
        {
            Name = "Matematika 1. dolgozat",
            SubjectId = math.Id,
            OrganizationUnitId = classOu.Id,
            CreatorId = teacher.Id,
            StartTime = now.AddMinutes(-10),
            EndTime = now.AddDays(7),
            IsActive = true,
            Questions =
            {
                new Question
                {
                    Text = "Mi az 2+2 eredménye?",
                    QuestionType = QuestionTypes.MultipleChoice,
                    Options = "3,4,5,6",
                    CorrectAnswer = "4",
                    MaxPoints = 1,
                    Order = 1
                },
                new Question
                {
                    Text = "Mi az 10/2 eredménye?",
                    QuestionType = QuestionTypes.MultipleChoice,
                    Options = "4,5,6,7",
                    CorrectAnswer = "5",
                    MaxPoints = 1,
                    Order = 2
                },
                new Question
                {
                    Text = "Oldd meg az x+5=10 egyenletet! (x = ?)",
                    QuestionType = QuestionTypes.ShortAnswer,
                    CorrectAnswer = "5",
                    MaxPoints = 2,
                    Order = 3
                },
                new Question
                {
                    Text = "Magyarázd meg a Pitagorasz-tételt!",
                    QuestionType = QuestionTypes.Essay,
                    MaxPoints = 5,
                    Order = 4
                }
            }
        };

        db.Exams.Add(exam);
        db.SaveChanges();
    }
}
