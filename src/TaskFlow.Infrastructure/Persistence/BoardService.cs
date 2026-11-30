using Microsoft.EntityFrameworkCore;
using TaskFlow.Application.Common;
using TaskFlow.Application.Tasks;
using TaskFlow.Core.Entities;
using TaskFlow.Core.Enums;

namespace TaskFlow.Infrastructure.Persistence;

internal class BoardService(AppDbContext db, IBoardNotifier notifier) : IBoardService
{
    public async Task<ServiceResult<BoardDto>> GetAsync(Guid userId, Guid projectId, Guid? assigneeId)
    {
        if (await db.RequireAsync<BoardDto>(userId, projectId, ProjectRole.Viewer) is { } denied) return denied;

        var q = db.Tasks.AsNoTracking().Where(t => t.ProjectId == projectId);
        if (assigneeId is { } a) q = q.Where(t => t.AssigneeId == a);

        var cards = await q
            .OrderBy(t => t.Position).ThenBy(t => t.CreatedAt)
            .Select(t => new BoardCardDto(
                t.Id, t.Title, t.Type, t.Priority, t.Status, t.AssigneeId, t.ParentTaskId, t.DueDate, t.Position,
                t.Labels.Select(l => new LabelDto(l.Id, l.Name, l.Color)).ToList()))
            .ToListAsync();

        var columns = Enum.GetValues<ProjectTaskStatus>()
            .Select(s => new BoardColumnDto(s, cards.Where(c => c.Status == s).ToList()))
            .ToList();

        return ServiceResult<BoardDto>.Ok(new BoardDto(projectId, columns));
    }

    public async Task<ServiceResult<BoardDto>> MoveAsync(Guid userId, Guid projectId, Guid taskId, MoveTaskRequest r)
    {
        if (await db.RequireAsync<BoardDto>(userId, projectId, ProjectRole.Member) is { } denied) return denied;
        if (!Enum.IsDefined(r.Status)) return Fail.Invalid<BoardDto>("Invalid status.");

        var task = await db.Tasks.FirstOrDefaultAsync(t => t.Id == taskId && t.ProjectId == projectId);
        if (task is null) return Fail.NotFound<BoardDto>("Task not found.");

        var column = await db.Tasks
            .Where(t => t.ProjectId == projectId && t.Status == r.Status && t.Id != taskId)
            .OrderBy(t => t.Position).ThenBy(t => t.CreatedAt)
            .ToListAsync();

        var oldStatus = task.Status;
        column.Insert(Math.Clamp(r.Index, 0, column.Count), task);
        for (var i = 0; i < column.Count; i++) column[i].Position = (i + 1) * 1000.0;

        if (oldStatus != r.Status)
        {
            task.Status = r.Status;
            task.UpdatedAt = DateTime.UtcNow;
            db.TaskActivities.Add(new TaskActivity
            {
                TaskId = taskId, ActorId = userId, Action = "StatusChanged",
                OldValue = oldStatus.ToString(), NewValue = r.Status.ToString()
            });
        }

        await db.SaveChangesAsync();
        await notifier.NotifyAsync(projectId, "TaskMoved", taskId, userId);
        return await GetAsync(userId, projectId, null);
    }
}
