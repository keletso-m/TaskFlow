using Microsoft.EntityFrameworkCore;
using TaskFlow.Application.Common;
using TaskFlow.Core.Entities;
using TaskFlow.Core.Enums;

namespace TaskFlow.Infrastructure.Persistence;

internal static class Fail
{
    public static ServiceResult<T> NotFound<T>(string m) => ServiceResult<T>.Fail(ServiceStatus.NotFound, m);
    public static ServiceResult<T> Forbidden<T>(string m) => ServiceResult<T>.Fail(ServiceStatus.Forbidden, m);
    public static ServiceResult<T> Invalid<T>(string m) => ServiceResult<T>.Fail(ServiceStatus.Invalid, m);
}

internal static class Access
{
    public static Task<ProjectMember?> MembershipAsync(this AppDbContext db, Guid userId, Guid projectId) =>
        db.ProjectMembers.AsNoTracking()
            .FirstOrDefaultAsync(m => m.ProjectId == projectId && m.UserId == userId);

    // Returns a failure result if the user may not act, or null if access is fine.
    public static async Task<ServiceResult<T>?> RequireAsync<T>(
        this AppDbContext db, Guid userId, Guid projectId, ProjectRole min)
    {
        var m = await db.MembershipAsync(userId, projectId);
        if (m is null) return Fail.NotFound<T>("Project not found.");
        if (m.Role < min) return Fail.Forbidden<T>($"{min} role required.");
        return null;
    }
}
