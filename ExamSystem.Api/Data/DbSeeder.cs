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

        // Hiányzó megnevezések pótlása (meglévő adatbázisnál is, pl. az új többes számú kulcsok)
        var existing = db.Terminologies.Select(t => new { t.EnvId, t.Key }).ToList()
            .Select(t => (t.EnvId, t.Key)).ToHashSet();
        foreach (var (envId, terms) in TerminologyKeys.Defaults)
        {
            foreach (var (key, value) in terms)
            {
                if (!existing.Contains((envId, key)))
                    db.Terminologies.Add(new Terminology { EnvId = envId, Key = key, Value = value });
            }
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
            password = GeneratePassword();
            logger.LogWarning("Superadmin létrehozva ({Email}) generált jelszóval – első belépés után változtasd meg!", email);
            PrintPasswordBox("ELSŐ INDÍTÁS – superadmin fiók létrehozva", email, password);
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

    /// <summary>
    /// Elfelejtett superadmin-jelszó visszaállítása (ExamSystem.exe --reset-superadmin-password).
    /// Csak az futtathatja, aki hozzáfér a géphez és az adatfájlokhoz. A fiókot újra aktiválja.
    /// </summary>
    public static bool ResetSuperAdminPassword(AppDbContext db, IConfiguration config)
    {
        var superAdmin = db.Users.OrderBy(u => u.Id).FirstOrDefault(u => u.Role == Roles.SuperAdmin);
        if (superAdmin == null)
        {
            Console.WriteLine("Nincs superadmin fiók az adatbázisban.");
            return false;
        }

        var password = config["Seed:SuperAdminPassword"];
        if (string.IsNullOrWhiteSpace(password))
            password = GeneratePassword();

        superAdmin.PasswordHash = PasswordHelper.HashPassword(password);
        superAdmin.IsActive = true;
        db.SaveChanges();

        PrintPasswordBox("Superadmin jelszó visszaállítva", superAdmin.Email, password);
        return true;
    }

    /// <summary>Könnyen begépelhető jelszó, félreolvasható karakterek (0/O, 1/l/I) nélkül.</summary>
    private static string GeneratePassword() =>
        RandomNumberGenerator.GetString("abcdefghjkmnpqrstuvwxyzABCDEFGHJKLMNPQRSTUVWXYZ23456789", 14);

    private static void PrintPasswordBox(string title, string email, string password)
    {
        Console.WriteLine();
        Console.WriteLine("  ╔══════════════════════════════════════════════════════════╗");
        Console.WriteLine($"  ║  {title,-56}║");
        Console.WriteLine($"  ║  Email:  {email,-48}║");
        Console.WriteLine($"  ║  Jelszó: {password,-48}║");
        Console.WriteLine("  ║  Jegyezd fel! Belépés után a jelszót megváltoztathatod.  ║");
        Console.WriteLine("  ╚══════════════════════════════════════════════════════════╝");
        Console.WriteLine();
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
