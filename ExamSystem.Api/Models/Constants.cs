namespace ExamSystem.Api.Models;

/// <summary>Szerepkörök. Az adatbázisban és a JWT-ben mindig kisbetűvel tároljuk.</summary>
public static class Roles
{
    public const string Student = "student";
    public const string Teacher = "teacher";
    public const string Admin = "admin";
    public const string SuperAdmin = "superadmin";

    // [Authorize(Roles = ...)]-hoz
    public const string Staff = "teacher,admin,superadmin";
    public const string Admins = "admin,superadmin";
    public const string Everyone = "student,teacher,admin,superadmin";

    public static readonly string[] All = { Student, Teacher, Admin, SuperAdmin };

    public static string Normalize(string? role) => (role ?? string.Empty).Trim().ToLowerInvariant();

    public static bool IsValid(string? role) => All.Contains(Normalize(role));

    public static bool IsAdminLevel(string? role) => Normalize(role) is Admin or SuperAdmin;
}

public static class AttemptStatus
{
    public const string InProgress = "in_progress";
    public const string Submitted = "submitted";
    public const string Graded = "graded";

    public static readonly string[] All = { InProgress, Submitted, Graded };
}

public static class QuestionTypes
{
    public const string MultipleChoice = "multiple_choice";
    public const string ShortAnswer = "short_answer";
    public const string Essay = "essay";

    public static readonly string[] All = { MultipleChoice, ShortAnswer, Essay };

    public static string Normalize(string? type) => (type ?? string.Empty).Trim().ToLowerInvariant();

    public static bool IsValid(string? type) => All.Contains(Normalize(type));
}
