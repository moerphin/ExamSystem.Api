namespace ExamSystem.Api.Services;

public static class PermissionService
{
    public static bool CanCreateStudent(string actorRole)
    {
        return actorRole is "admin" or "superadmin" or "teacher";
    }

    public static bool CanCreateTeacher(string actorRole)
    {
        return actorRole is "admin" or "superadmin";
    }

    public static bool CanCreateAdmin(string actorRole)
    {
        return actorRole is "admin" or "superadmin";
    }

    public static bool CanAssignOrganization(string actorRole)
    {
        return actorRole is "admin" or "superadmin" or "teacher";
    }
    public static bool CanModifyName(string actorRole, string targetRole)
    {
        if (actorRole == "student") return false;
        if (actorRole == "teacher") return targetRole == "student";
        if (actorRole == "admin") return targetRole is "student" or "teacher";
        if (actorRole == "superadmin") return true;
        return false;
    }

    public static bool CanModifyEmail(string actorRole, string targetRole)
    {
        if (actorRole == "admin") return targetRole != "superadmin";
        if (actorRole == "superadmin") return true;
        return false;
    }

    public static bool CanModifyPassword(string actorRole, string targetRole)
    {
        if (actorRole == "student" || actorRole == "teacher")
            return actorRole == targetRole;

        if (actorRole == "admin")
            return targetRole is "student" or "teacher";

        if (actorRole == "superadmin")
            return true;

        return false;
    }

    public static bool CanModifyRole(string actorRole, string targetRole)
    {
        if (actorRole is "admin" or "superadmin")
            return targetRole != "superadmin";

        return false;
    }

    public static bool CanModifyActive(string actorRole, string targetRole)
    {
        if (targetRole == "superadmin") return false;

        if (actorRole == "teacher") return targetRole == "student";

        if (actorRole == "admin") return targetRole is "student" or "teacher" or "admin";

        if (actorRole == "superadmin") return targetRole != "superadmin";

        return false;
    }

    public static bool CanCreateOu(string actorRole)
    {
        return actorRole is "admin" or "superadmin";
    }

    public static bool CanModifyOu(string actorRole)
    {
        return actorRole is "admin" or "superadmin";
    }

    public static bool CanChangeOuActive(string actorRole)
    {
        return actorRole is "admin" or "superadmin";
    }

    public static bool CanListOu(string actorRole)
    {
        return true;
    }
    public static bool CanCreateSubject(string actorRole)
    {
        return actorRole is "Admin" or "SuperAdmin";
    }
    public static bool CanModifySubject(string actorRole)
    {
        return actorRole is "Admin" or "SuperAdmin";
    }
    public static bool CanChangeSubjectActive(string actorRole)
    {
        return actorRole is "Admin" or "SuperAdmin";
    }
    public static bool CanListSubject(string actorRole)
    {
        return true;
    }
    public static bool CanAssignSubject(string actorRole)
    {
        return actorRole is "admin" or "superadmin" or "teacher";
    }
}
