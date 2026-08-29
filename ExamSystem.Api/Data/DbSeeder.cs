using ExamSystem.Api.Models;
using ExamSystem.Api.Utils;

namespace ExamSystem.Api.Data;

public static class DbSeeder
{
    public static void Seed(AppDbContext db)
    {
        // 1. SYSTEM SETTINGS
        if (!db.SystemSettings.Any())
        {
            db.SystemSettings.Add(new SystemSettings
            {
                Key = "Environment",
                Value = "1" // 1 = iskolai, 2 = vállalati
            });
        }

        // 2. TERMINOLOGY
        if (!db.Terminologies.Any())
        {
            // Environment = 1 → iskolai
            db.Terminologies.AddRange(new[]
            {
                new Terminology { EnvId = 1, Key = "Subject", Value = "Tantárgy" },
                new Terminology { EnvId = 1, Key = "OrganizationUnit", Value = "Osztály" },
                new Terminology { EnvId = 1, Key = "Teacher", Value = "Tanár" },
                new Terminology { EnvId = 1, Key = "Student", Value = "Diák" }
            });

            // Environment = 2 → vállalati
            db.Terminologies.AddRange(new[]
            {
                new Terminology { EnvId = 2, Key = "Subject", Value = "Témakör" },
                new Terminology { EnvId = 2, Key = "OrganizationUnit", Value = "Részleg" },
                new Terminology { EnvId = 2, Key = "Teacher", Value = "Oktató" },
                new Terminology { EnvId = 2, Key = "Student", Value = "Tanuló" }
            });
        }

        // 3. ORGANIZATION UNITS (üresen hagyjuk, felületről töltendő)

        // 4. SUBJECTS (üresen hagyjuk, felületről töltendő)
        
        // 5. SUPERADMIN
        if (!db.Users.Any(u => u.Role == "superadmin"))
        {
            var superAdmin = new User
            {
                Name = "superadmin",
                Email = "superadmin@system.local",
                Role = "superadmin",
                IsActive = true,
                PasswordHash = PasswordHelper.HashPassword("passw0rd")
            };
        
            db.Users.Add(superAdmin);
        }

        db.SaveChanges();
    }
}
