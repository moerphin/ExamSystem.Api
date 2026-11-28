using ExamSystem.Api.Data;
using ExamSystem.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace ExamSystem.Api.Services;

/// <summary>Egy tanár hatóköre: azok a szervezeti egységek és tantárgyak, amelyekhez hozzá van rendelve.</summary>
public record TeacherScope(HashSet<int> OrganizationUnitIds, HashSet<int> SubjectIds)
{
    public bool CoversExam(int organizationUnitId, int subjectId) =>
        OrganizationUnitIds.Contains(organizationUnitId) && SubjectIds.Contains(subjectId);

    public bool CoversStudent(User student) =>
        student.PrimaryOrganizationUnitId is int ouId && OrganizationUnitIds.Contains(ouId);
}

/// <summary>
/// Adatfüggő jogosultság-ellenőrzések (ki melyik vizsgát / felhasználót kezelheti).
/// A tisztán szerepkör alapú szabályok a <see cref="PermissionService"/>-ben vannak.
/// </summary>
public class AccessService
{
    private readonly AppDbContext _db;
    private TeacherScope? _cachedScope;
    private int _cachedScopeUserId;

    public AccessService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<TeacherScope> GetTeacherScopeAsync(int teacherId)
    {
        if (_cachedScope != null && _cachedScopeUserId == teacherId)
            return _cachedScope;

        var teacher = await _db.Users
            .AsNoTracking()
            .Where(u => u.Id == teacherId)
            .Select(u => new
            {
                OuIds = u.OrganizationUnits.Select(o => o.Id).ToList(),
                SubjectIds = u.Subjects.Select(s => s.Id).ToList()
            })
            .FirstOrDefaultAsync();

        _cachedScope = teacher == null
            ? new TeacherScope(new HashSet<int>(), new HashSet<int>())
            : new TeacherScope(teacher.OuIds.ToHashSet(), teacher.SubjectIds.ToHashSet());
        _cachedScopeUserId = teacherId;
        return _cachedScope;
    }

    /// <summary>Admin/superadmin minden vizsgát kezelhet, tanár csak a saját egységéhez ÉS tantárgyához tartozókat.</summary>
    public async Task<bool> CanManageExamAsync(string actorRole, int actorId, int organizationUnitId, int subjectId)
    {
        if (Roles.IsAdminLevel(actorRole))
            return true;

        if (actorRole != Roles.Teacher)
            return false;

        var scope = await GetTeacherScopeAsync(actorId);
        return scope.CoversExam(organizationUnitId, subjectId);
    }

    public Task<bool> CanManageExamAsync(string actorRole, int actorId, Exam exam) =>
        CanManageExamAsync(actorRole, actorId, exam.OrganizationUnitId, exam.SubjectId);

    /// <summary>A vizsgák szűrése a szereplő hatókörére.</summary>
    public async Task<IQueryable<Exam>> ScopeExamsAsync(IQueryable<Exam> query, string actorRole, int actorId)
    {
        if (Roles.IsAdminLevel(actorRole))
            return query;

        if (actorRole != Roles.Teacher)
            return query.Where(e => false);

        var scope = await GetTeacherScopeAsync(actorId);
        var ouIds = scope.OrganizationUnitIds.ToList();
        var subjectIds = scope.SubjectIds.ToList();
        return query.Where(e => ouIds.Contains(e.OrganizationUnitId) && subjectIds.Contains(e.SubjectId));
    }

    /// <summary>
    /// A célfelhasználó a szereplő hatókörébe esik-e (a szerepkör-mátrixon felül).
    /// Admin mindenkit, bárki önmagát, tanár csak a saját szervezeti egységeibe tartozó diákokat.
    /// </summary>
    public async Task<bool> IsInActorScopeAsync(string actorRole, int actorId, User target)
    {
        if (Roles.IsAdminLevel(actorRole) || target.Id == actorId)
            return true;

        if (actorRole != Roles.Teacher || target.Role != Roles.Student)
            return false;

        var scope = await GetTeacherScopeAsync(actorId);
        return scope.CoversStudent(target);
    }

    /// <summary>Diák csak a saját egységének és saját tantárgyának vizsgáját írhatja meg.</summary>
    public Task<bool> StudentCanTakeExamAsync(int studentId, Exam exam)
    {
        return _db.Users.AnyAsync(u =>
            u.Id == studentId &&
            u.Role == Roles.Student &&
            u.IsActive &&
            u.PrimaryOrganizationUnitId == exam.OrganizationUnitId &&
            u.PrimaryOrganizationUnit!.IsActive &&
            u.Subjects.Any(s => s.Id == exam.SubjectId && s.IsActive));
    }
}
