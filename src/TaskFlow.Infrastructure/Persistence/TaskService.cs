using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using TaskFlow.Application.Common;
using TaskFlow.Application.Tasks;
using TaskFlow.Core.Entities;
using TaskFlow.Core.Enums;

namespace TaskFlow.Infrastructure.Persistence;

internal class TaskService(AppDbContext db, IBoardNotifier notifier) : ITaskService
{
    private static readonly Expression<Func<ProjectTask, TaskDto>> ToDto = t => new TaskDto(
        t.Id, t.ProjectId, t.Title, t.Description, t.Type, t.Priority, t.Status,
        t.ReporterId, t.AssigneeId, t.DueDate, t.ParentTaskId, t.CreatedAt, t.UpdatedAt);

    private Task<ProjectMember?> MembershipAsync(Guid userId, Guid projectId) =>
        db.ProjectMembers.AsNoTracking()
            .FirstOrDefaultAsync(m => m.ProjectId == projectId && m.UserId == userId);

    private Task<bool> IsMemberAsync(Guid projectId, Guid userId) =>
        db.ProjectMembers.AnyAsync(m => m.ProjectId == projectId && m.UserId == userId);

    private static ServiceResult<T> Fail<T>(ServiceStatus status, string message) =>
        ServiceResult<T>.Fail(status, message);

    private async Task<ServiceResult<T>?> CheckAccessAsync<T>(Guid userId, Guid projectId, ProjectRole min)
    {
        var m = await MembershipAsync(userId, projectId);
        if (m is null) return Fail<T>(ServiceStatus.NotFound, "Project not found.");
        if (m.Role < min) return Fail<T>(ServiceStatus.Forbidden, $"{min} role required.");
        return null;
    }

    public async Task<ServiceResult<TaskDto>> CreateAsync(Guid userId, Guid projectId, CreateTaskRequest r)
    {
        if (await CheckAccessAsync<TaskDto>(userId, projectId, ProjectRole.Member) is { } denied) return denied;
        if (string.IsNullOrWhiteSpace(r.Title))
            return Fail<TaskDto>(ServiceStatus.Invalid, "Title is required.");
        if (r.AssigneeId is { } a && !await IsMemberAsync(projectId, a))
            return Fail<TaskDto>(ServiceStatus.Invalid, "Assignee must be a project member.");

        if (r.ParentTaskId is { } p)
        {
            var parent = await db.Tasks.AsNoTracking()
                .Where(t => t.Id == p && t.ProjectId == projectId)
                .Select(t => new { t.ParentTaskId })
                .FirstOrDefaultAsync();
            if (parent is null)
                return Fail<TaskDto>(ServiceStatus.Invalid, "Parent task not found in this project.");
            if (parent.ParentTaskId is not null)
                return Fail<TaskDto>(ServiceStatus.Invalid, "Subtasks cannot have subtasks.");
        }

        var task = new ProjectTask
        {
            ProjectId = projectId,
            Title = r.Title.Trim(),
            Description = r.Description?.Trim(),
            Type = r.Type,
            Priority = r.Priority,
            ReporterId = userId,
            AssigneeId = r.AssigneeId,
            DueDate = r.DueDate?.ToUniversalTime(),
            ParentTaskId = r.ParentTaskId,
            Position = (await db.Tasks.Where(t => t.ProjectId == projectId && t.Status == ProjectTaskStatus.Todo)
                .MaxAsync(t => (double?)t.Position) ?? 0) + 1000
        };
        db.TaskActivities.Add(new TaskActivity { TaskId = task.Id, ActorId = userId, Action = "Created", NewValue = task.Title });

        db.Tasks.Add(task);
        await db.SaveChangesAsync();
        await notifier.NotifyAsync(projectId, "TaskCreated", task.Id, userId);
        return await GetAsync(userId, projectId, task.Id);
    }

    public async Task<ServiceResult<List<TaskDto>>> ListAsync(Guid userId, Guid projectId, TaskFilter f)
    {
        if (await CheckAccessAsync<List<TaskDto>>(userId, projectId, ProjectRole.Viewer) is { } denied) return denied;

        var q = db.Tasks.AsNoTracking().Where(t => t.ProjectId == projectId);
        if (f.Status is { } s) q = q.Where(t => t.Status == s);
        if (f.Priority is { } pr) q = q.Where(t => t.Priority == pr);
        if (f.AssigneeId is { } a) q = q.Where(t => t.AssigneeId == a);
        if (!string.IsNullOrWhiteSpace(f.Search))
        {
            var term = $"%{f.Search.Trim()}%";
            q = q.Where(t => EF.Functions.ILike(t.Title, term)
                          || (t.Description != null && EF.Functions.ILike(t.Description, term)));
        }

        var list = await q.OrderByDescending(t => t.CreatedAt).Select(ToDto).ToListAsync();
        return ServiceResult<List<TaskDto>>.Ok(list);
    }

    public async Task<ServiceResult<TaskDto>> GetAsync(Guid userId, Guid projectId, Guid taskId)
    {
        if (await CheckAccessAsync<TaskDto>(userId, projectId, ProjectRole.Viewer) is { } denied) return denied;

        var dto = await db.Tasks.AsNoTracking()
            .Where(t => t.Id == taskId && t.ProjectId == projectId)
            .Select(ToDto)
            .FirstOrDefaultAsync();
        return dto is null
            ? Fail<TaskDto>(ServiceStatus.NotFound, "Task not found.")
            : ServiceResult<TaskDto>.Ok(dto);
    }

    public async Task<ServiceResult<TaskDto>> UpdateAsync(Guid userId, Guid projectId, Guid taskId, UpdateTaskRequest r)
    {
        if (await CheckAccessAsync<TaskDto>(userId, projectId, ProjectRole.Member) is { } denied) return denied;
        if (string.IsNullOrWhiteSpace(r.Title))
            return Fail<TaskDto>(ServiceStatus.Invalid, "Title is required.");
        if (r.AssigneeId is { } a && !await IsMemberAsync(projectId, a))
            return Fail<TaskDto>(ServiceStatus.Invalid, "Assignee must be a project member.");

        var task = await db.Tasks.FirstOrDefaultAsync(t => t.Id == taskId && t.ProjectId == projectId);
        if (task is null) return Fail<TaskDto>(ServiceStatus.NotFound, "Task not found.");

        void Log(string action, string? from, string? to) =>
            db.TaskActivities.Add(new TaskActivity { TaskId = task.Id, ActorId = userId, Action = action, OldValue = from, NewValue = to });

        var title = r.Title.Trim();
        if (task.Title != title) { Log("TitleChanged", task.Title, title); task.Title = title; }
        if (task.Status != r.Status) { Log("StatusChanged", task.Status.ToString(), r.Status.ToString()); task.Status = r.Status; }
        if (task.Priority != r.Priority) { Log("PriorityChanged", task.Priority.ToString(), r.Priority.ToString()); task.Priority = r.Priority; }
        if (task.AssigneeId != r.AssigneeId)
        {
            Log("AssigneeChanged", task.AssigneeId?.ToString(), r.AssigneeId?.ToString());
            task.AssigneeId = r.AssigneeId;
        }

        task.Type = r.Type;
        task.Description = r.Description?.Trim();
        task.DueDate = r.DueDate?.ToUniversalTime();
        task.UpdatedAt = DateTime.UtcNow;

        await db.SaveChangesAsync();
        await notifier.NotifyAsync(projectId, "TaskUpdated", taskId, userId);
        return await GetAsync(userId, projectId, taskId);
    }

    public async Task<ServiceResult<bool>> DeleteAsync(Guid userId, Guid projectId, Guid taskId)
    {
        var m = await MembershipAsync(userId, projectId);
        if (m is null) return Fail<bool>(ServiceStatus.NotFound, "Project not found.");
        if (m.Role < ProjectRole.Member) return Fail<bool>(ServiceStatus.Forbidden, "Member role required.");

        var reporterId = await db.Tasks
            .Where(t => t.Id == taskId && t.ProjectId == projectId)
            .Select(t => (Guid?)t.ReporterId)
            .FirstOrDefaultAsync();
        if (reporterId is null) return Fail<bool>(ServiceStatus.NotFound, "Task not found.");
        if (m.Role < ProjectRole.Admin && reporterId != userId)
            return Fail<bool>(ServiceStatus.Forbidden, "Only admins or the reporter can delete a task.");

        await db.Tasks.Where(t => t.Id == taskId && t.ProjectId == projectId).ExecuteDeleteAsync();
        await notifier.NotifyAsync(projectId, "TaskDeleted", taskId, userId);
        return ServiceResult<bool>.Ok(true);
    }

    public async Task<ServiceResult<List<ActivityDto>>> ActivityAsync(Guid userId, Guid projectId, Guid taskId)
    {
        if (await CheckAccessAsync<List<ActivityDto>>(userId, projectId, ProjectRole.Viewer) is { } denied) return denied;
        if (!await db.Tasks.AnyAsync(t => t.Id == taskId && t.ProjectId == projectId))
            return Fail<List<ActivityDto>>(ServiceStatus.NotFound, "Task not found.");

        var items = await (
            from a in db.TaskActivities.AsNoTracking()
            where a.TaskId == taskId
            join u in db.Users on a.ActorId equals u.Id
            orderby a.CreatedAt descending
            select new ActivityDto(a.Id, u.DisplayName, a.Action, a.OldValue, a.NewValue, a.CreatedAt)
        ).ToListAsync();

        return ServiceResult<List<ActivityDto>>.Ok(items);
    }
}
