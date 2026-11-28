using ExamSystem.Api.Models;
using ExamSystem.Api.Services;

namespace ExamSystem.Tests;

public class PermissionServiceTests
{
    [Fact]
    public void Student_cannot_change_another_students_password()
    {
        Assert.False(PermissionService.CanModifyPassword(Roles.Student, actorId: 10, Roles.Student, targetId: 11));
    }

    [Fact]
    public void Teacher_cannot_change_another_teachers_password()
    {
        Assert.False(PermissionService.CanModifyPassword(Roles.Teacher, 10, Roles.Teacher, 11));
    }

    [Theory]
    [InlineData(Roles.Student)]
    [InlineData(Roles.Teacher)]
    [InlineData(Roles.Admin)]
    [InlineData(Roles.SuperAdmin)]
    public void Everyone_can_change_own_password(string role)
    {
        Assert.True(PermissionService.CanModifyPassword(role, 5, role, 5));
    }

    [Fact]
    public void Admin_cannot_reset_other_admin_or_superadmin_password()
    {
        Assert.False(PermissionService.CanModifyPassword(Roles.Admin, 1, Roles.Admin, 2));
        Assert.False(PermissionService.CanModifyPassword(Roles.Admin, 1, Roles.SuperAdmin, 2));
        Assert.True(PermissionService.CanModifyPassword(Roles.Admin, 1, Roles.Teacher, 2));
    }

    [Theory]
    [InlineData(Roles.Admin)]
    [InlineData(Roles.SuperAdmin)]
    public void Nobody_can_grant_superadmin(string actor)
    {
        Assert.False(PermissionService.CanModifyRole(actor, 1, Roles.Teacher, 2, Roles.SuperAdmin));
        Assert.False(PermissionService.CanModifyRole(actor, 1, Roles.Teacher, 2, "SuperAdmin"));
    }

    [Fact]
    public void Nobody_can_change_own_role()
    {
        Assert.False(PermissionService.CanModifyRole(Roles.Admin, 1, Roles.Admin, 1, Roles.Teacher));
        Assert.False(PermissionService.CanModifyRole(Roles.SuperAdmin, 1, Roles.SuperAdmin, 1, Roles.Admin));
    }

    [Fact]
    public void Admin_can_only_change_student_or_teacher_role_and_rejects_unknown_roles()
    {
        Assert.True(PermissionService.CanModifyRole(Roles.Admin, 1, Roles.Student, 2, Roles.Teacher));
        Assert.False(PermissionService.CanModifyRole(Roles.Admin, 1, Roles.Admin, 2, Roles.Teacher));
        Assert.False(PermissionService.CanModifyRole(Roles.Admin, 1, Roles.Student, 2, "hacker"));
    }

    [Fact]
    public void Nobody_can_deactivate_themselves_or_a_superadmin()
    {
        Assert.False(PermissionService.CanModifyActive(Roles.Admin, 1, Roles.Admin, 1));
        Assert.False(PermissionService.CanModifyActive(Roles.SuperAdmin, 1, Roles.SuperAdmin, 2));
        Assert.True(PermissionService.CanModifyActive(Roles.Teacher, 1, Roles.Student, 2));
        Assert.False(PermissionService.CanModifyActive(Roles.Teacher, 1, Roles.Teacher, 2));
    }

    [Fact]
    public void Role_checks_are_case_insensitive()
    {
        Assert.True(PermissionService.CanCreateTeacher("Admin"));
        Assert.True(PermissionService.CanAssign(" SuperAdmin ", "Teacher"));
        Assert.False(PermissionService.CanAssign("Teacher", "Teacher"));
    }
}
