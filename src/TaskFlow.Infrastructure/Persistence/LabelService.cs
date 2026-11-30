using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using TaskFlow.Application.Common;
using TaskFlow.Application.Tasks;
using TaskFlow.Core.Entities;
using TaskFlow.Core.Enums;

namespace TaskFlow.Infrastructure.Persistence;

internal partial class LabelService(AppDbContext db) : ILabelService
{
    [GeneratedRegex("^#[0-9A-Fa-f]{6}$")]
    private static partial Regex HexColor();

    private static LabelDto ToDto(TaskLabel l) => new(l.Id, l.Name, l.Color);

    public async Task<ServiceResult<LabelDto>> CreateAsync(Guid userId, Guid projectId, CreateLabelRequest r)
    {
        if (await db.RequireAsync<LabelDto>(userId, projectId, ProjectRole.Member) is { } denied) return denied;

        var name = r.Name?.Trim() ?? "";
        if (name.Length is 0 or > 50) return Fail.Invalid<LabelDto>("Name must be 1-50 characters.");
        var color = string.IsNullOrWhiteSpace(r.Color) ? "#6B7280" : r.Color.Trim();
        if (!HexColor().IsMatch(color)) return Fail.Invalid<LabelDto>("Color must be a hex value like #FF8800.");

        var lower = name.ToLower();
        if (await db.TaskLabels.AnyAsync(l => l.ProjectId == projectId && l.Name.ToLower() == lower))
            return Fail.Invalid<LabelDto>("A label with that name already exists.");

        var label = new TaskLabel { ProjectId = projectId, Name = name, Color = color };
        db.TaskLabels.Add(label);
        await db.SaveChangesAsync();
        return ServiceResult<LabelDto>.Ok(ToDto(label));
    }

    public async Task<ServiceResult<List<LabelDto>>> ListAsync(Guid userId, Guid projectId)
    {
        if (await db.RequireAsync<List<LabelDto>>(userId, projectId, ProjectRole.Viewer) is { } denied) return denied;

        var list = await db.TaskLabels.AsNoTracking()
            .Where(l => l.ProjectId == projectId)
            .OrderBy(l => l.Name)
            .Select(l => new LabelDto(l.Id, l.Name, l.Color))
            .ToListAsync();
        return ServiceResult<List<LabelDto>>.Ok(list);
    }

    public async Task<ServiceResult<bool>> DeleteAsync(Guid userId, Guid projectId, Guid labelId)
    {
        if (await db.RequireAsync<bool>(userId, projectId, ProjectRole.Admin) is { } denied) return denied;

        var deleted = await db.TaskLabels
            .Where(l => l.Id == labelId && l.ProjectId == projectId)
            .ExecuteDeleteAsync();
        return deleted == 0
            ? Fail.NotFound<bool>("Label not found.")
            : ServiceResult<bool>.Ok(true);
    }

    public async Task<ServiceResult<List<LabelDto>>> TaskLabelsAsync(Guid userId, Guid projectId, Guid taskId)
    {
        if (await db.RequireAsync<List<LabelDto>>(userId, projectId, ProjectRole.Viewer) is { } denied) return denied;
        if (!await db.Tasks.AnyAsync(t => t.Id == taskId && t.ProjectId == projectId))
            return Fail.NotFound<List<LabelDto>>("Task not found.");

        var labels = await db.Tasks.AsNoTracking()
            .Where(t => t.Id == taskId)
            .SelectMany(t => t.Labels)
            .OrderBy(l => l.Name)
            .Select(l => new LabelDto(l.Id, l.Name, l.Color))
            .ToListAsync();
        return ServiceResult<List<LabelDto>>.Ok(labels);
    }

    public Task<ServiceResult<List<LabelDto>>> AssignAsync(Guid userId, Guid projectId, Guid taskId, Guid labelId) =>
        ChangeAsync(userId, projectId, taskId, labelId, add: true);

    public Task<ServiceResult<List<LabelDto>>> UnassignAsync(Guid userId, Guid projectId, Guid taskId, Guid labelId) =>
        ChangeAsync(userId, projectId, taskId, labelId, add: false);

    private async Task<ServiceResult<List<LabelDto>>> ChangeAsync(
        Guid userId, Guid projectId, Guid taskId, Guid labelId, bool add)
    {
        if (await db.RequireAsync<List<LabelDto>>(userId, projectId, ProjectRole.Member) is { } denied) return denied;

        var task = await db.Tasks.Include(t => t.Labels)
            .FirstOrDefaultAsync(t => t.Id == taskId && t.ProjectId == projectId);
        if (task is null) return Fail.NotFound<List<LabelDto>>("Task not found.");

        var label = await db.TaskLabels.FirstOrDefaultAsync(l => l.Id == labelId && l.ProjectId == projectId);
        if (label is null) return Fail.NotFound<List<LabelDto>>("Label not found.");

        var existing = task.Labels.FirstOrDefault(l => l.Id == labelId);
        if (add && existing is null)
        {
            task.Labels.Add(label);
            db.TaskActivities.Add(new TaskActivity { TaskId = task.Id, ActorId = userId, Action = "LabelAdded", NewValue = label.Name });
        }
        else if (!add && existing is not null)
        {
            task.Labels.Remove(existing);
            db.TaskActivities.Add(new TaskActivity { TaskId = task.Id, ActorId = userId, Action = "LabelRemoved", OldValue = label.Name });
        }

        await db.SaveChangesAsync();
        return ServiceResult<List<LabelDto>>.Ok(task.Labels.OrderBy(l => l.Name).Select(ToDto).ToList());
    }
}
