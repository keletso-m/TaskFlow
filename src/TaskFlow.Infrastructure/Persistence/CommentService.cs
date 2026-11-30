using Microsoft.EntityFrameworkCore;
using TaskFlow.Application.Common;
using TaskFlow.Application.Tasks;
using TaskFlow.Core.Entities;
using TaskFlow.Core.Enums;

namespace TaskFlow.Infrastructure.Persistence;

internal class CommentService(AppDbContext db) : ICommentService
{
    private Task<bool> TaskExistsAsync(Guid projectId, Guid taskId) =>
        db.Tasks.AnyAsync(t => t.Id == taskId && t.ProjectId == projectId);

    public async Task<ServiceResult<CommentDto>> AddAsync(Guid userId, Guid projectId, Guid taskId, CreateCommentRequest r)
    {
        if (await db.RequireAsync<CommentDto>(userId, projectId, ProjectRole.Member) is { } denied) return denied;
        if (string.IsNullOrWhiteSpace(r.Body) || r.Body.Length > 4000)
            return Fail.Invalid<CommentDto>("Comment must be 1-4000 characters.");
        if (!await TaskExistsAsync(projectId, taskId)) return Fail.NotFound<CommentDto>("Task not found.");

        var comment = new TaskComment { TaskId = taskId, AuthorId = userId, Body = r.Body.Trim() };
        db.TaskComments.Add(comment);
        await db.SaveChangesAsync();

        var name = await db.Users.Where(u => u.Id == userId).Select(u => u.DisplayName).FirstAsync();
        return ServiceResult<CommentDto>.Ok(
            new CommentDto(comment.Id, taskId, userId, name, comment.Body, comment.CreatedAt));
    }

    public async Task<ServiceResult<List<CommentDto>>> ListAsync(Guid userId, Guid projectId, Guid taskId)
    {
        if (await db.RequireAsync<List<CommentDto>>(userId, projectId, ProjectRole.Viewer) is { } denied) return denied;
        if (!await TaskExistsAsync(projectId, taskId)) return Fail.NotFound<List<CommentDto>>("Task not found.");

        var items = await (
            from c in db.TaskComments.AsNoTracking()
            where c.TaskId == taskId
            join u in db.Users on c.AuthorId equals u.Id
            orderby c.CreatedAt
            select new CommentDto(c.Id, c.TaskId, c.AuthorId, u.DisplayName, c.Body, c.CreatedAt)
        ).ToListAsync();

        return ServiceResult<List<CommentDto>>.Ok(items);
    }

    public async Task<ServiceResult<bool>> DeleteAsync(Guid userId, Guid projectId, Guid taskId, Guid commentId)
    {
        var m = await db.MembershipAsync(userId, projectId);
        if (m is null) return Fail.NotFound<bool>("Project not found.");

        var authorId = await db.TaskComments
            .Where(c => c.Id == commentId && c.TaskId == taskId && c.Task.ProjectId == projectId)
            .Select(c => (Guid?)c.AuthorId)
            .FirstOrDefaultAsync();
        if (authorId is null) return Fail.NotFound<bool>("Comment not found.");
        if (authorId != userId && m.Role < ProjectRole.Admin)
            return Fail.Forbidden<bool>("Only the author or an admin can delete a comment.");

        await db.TaskComments.Where(c => c.Id == commentId).ExecuteDeleteAsync();
        return ServiceResult<bool>.Ok(true);
    }
}
