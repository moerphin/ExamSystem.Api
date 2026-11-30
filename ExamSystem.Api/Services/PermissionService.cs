using ExamSystem.Api.Models;

namespace ExamSystem.Api.Services;

/// <summary>
/// Szerepkör alapú jogosultsági mátrix (tiszta függvények, adatbázis nélkül).
/// Az adatfüggő hatókör-ellenőrzés (pl. tanár csak a saját osztályának diákjait) az <see cref="AccessService"/>-ben van,
/// a kettőt a controllerek együtt alkalmazzák.
/// </summary>
public static class PermissionService
{
    private static string N(string? role) => Roles.Normalize(role);

    // ---------------------------------------------------------
    // Felhasználó létrehozása
    // ---------------------------------------------------------
    public static bool CanCreateStudent(string actorRole) => N(actorRole) is Roles.Teacher or Roles.Admin or Roles.SuperAdmin;

    public static bool CanCreateTeacher(string actorRole) => Roles.IsAdminLevel(actorRole);

    public static bool CanCreateAdmin(string actorRole) => Roles.IsAdminLevel(actorRole);

    // ---------------------------------------------------------
    // Hozzárendelések
    // Tanár csak diákot rendelhet (a saját egységéhez / tantárgyához – ezt az AccessService ellenőrzi).
    // ---------------------------------------------------------
    public static bool CanAssign(string actorRole, string targetRole)
    {
        var actor = N(actorRole);
        var target = N(targetRole);

        if (target == Roles.SuperAdmin) return false;
        if (actor == Roles.Teacher) return target == Roles.Student;
        if (actor == Roles.Admin) return target is Roles.Student or Roles.Teacher;
        if (actor == Roles.SuperAdmin) return true;
        return false;
    }

    // ---------------------------------------------------------
    // Felhasználói adatok módosítása
    // ---------------------------------------------------------
    public static bool CanModifyName(string actorRole, int actorId, string targetRole, int targetId)
    {
        if (actorId == targetId) return true; // saját név

        var actor = N(actorRole);
        var target = N(targetRole);

        if (actor == Roles.Teacher) return target == Roles.Student;
        if (actor == Roles.Admin) return target is Roles.Student or Roles.Teacher;
        if (actor == Roles.SuperAdmin) return target != Roles.SuperAdmin;
        return false;
    }

    public static bool CanModifyEmail(string actorRole, int actorId, string targetRole, int targetId)
    {
        var actor = N(actorRole);
        var target = N(targetRole);

        if (actorId == targetId) return actor is Roles.Admin or Roles.SuperAdmin;
        if (actor == Roles.Admin) return target is Roles.Student or Roles.Teacher;
        if (actor == Roles.SuperAdmin) return target != Roles.SuperAdmin;
        return false;
    }

    /// <summary>
    /// Saját jelszót mindenki módosíthat (a régi jelszó megadásával – ezt a controller ellenőrzi).
    /// Más jelszavát csak magasabb szintű szerepkör állíthatja vissza.
    /// </summary>
    public static bool CanModifyPassword(string actorRole, int actorId, string targetRole, int targetId)
    {
        if (actorId == targetId) return true;

        var actor = N(actorRole);
        var target = N(targetRole);

        // tanár a diák jelszavát állíthatja vissza (hogy a saját diákja-e, azt az AccessService ellenőrzi)
        if (actor == Roles.Teacher) return target == Roles.Student;
        if (actor == Roles.Admin) return target is Roles.Student or Roles.Teacher;
        if (actor == Roles.SuperAdmin) return target != Roles.SuperAdmin;
        return false;
    }

    /// <summary>
    /// Saját szerepkört senki nem módosíthat, superadmin szerepkört senki nem adhat és nem vehet el.
    /// Admin csak diák/tanár szerepkörét módosíthatja, legfeljebb adminná.
    /// </summary>
    public static bool CanModifyRole(string actorRole, int actorId, string targetRole, int targetId, string newRole)
    {
        if (actorId == targetId) return false;
        if (!Roles.IsValid(newRole)) return false;

        var actor = N(actorRole);
        var target = N(targetRole);
        var role = N(newRole);

        if (target == Roles.SuperAdmin || role == Roles.SuperAdmin) return false;
        if (actor == Roles.Admin) return target is Roles.Student or Roles.Teacher;
        if (actor == Roles.SuperAdmin) return true;
        return false;
    }

    public static bool CanModifyActive(string actorRole, int actorId, string targetRole, int targetId)
    {
        if (actorId == targetId) return false; // saját magát senki nem tilthatja le

        var actor = N(actorRole);
        var target = N(targetRole);

        if (target == Roles.SuperAdmin) return false;
        if (actor == Roles.Teacher) return target == Roles.Student;
        if (actor == Roles.Admin) return target is Roles.Student or Roles.Teacher;
        if (actor == Roles.SuperAdmin) return true;
        return false;
    }

    /// <summary>
    /// Törlés: admin diákot és tanárt, superadmin bárkit (kivéve superadmint); saját magát senki.
    /// (Hogy van-e a felhasználóhoz eredmény vagy vizsga, azt a controller ellenőrzi.)
    /// </summary>
    public static bool CanDeleteUser(string actorRole, int actorId, string targetRole, int targetId)
    {
        if (actorId == targetId) return false;

        var actor = N(actorRole);
        var target = N(targetRole);

        if (target == Roles.SuperAdmin) return false;
        if (actor == Roles.Admin) return target is Roles.Student or Roles.Teacher;
        if (actor == Roles.SuperAdmin) return true;
        return false;
    }

    // ---------------------------------------------------------
    // Szervezeti egységek, tantárgyak
    // ---------------------------------------------------------
    public static bool CanManageOrganizationUnits(string actorRole) => Roles.IsAdminLevel(actorRole);

    public static bool CanManageSubjects(string actorRole) => Roles.IsAdminLevel(actorRole);
}
