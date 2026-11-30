using TaskFlow.Application.Common;
using TaskFlow.Core.Enums;

namespace TaskFlow.Application.Tasks;

public record CreateTaskRequest(
    string Title, string? Description = null,
    TaskType Type = TaskType.Feature, TaskPriority Priority = TaskPriority.Medium,
    Guid? AssigneeId = null, DateTime? DueDate = null, Guid? ParentTaskId = null);

public record UpdateTaskRequest(
    string Title, string? Description, TaskType Type, TaskPriority Priority,
    ProjectTaskStatus Status, Guid? AssigneeId, DateTime? DueDate);

public record TaskFilter(
    ProjectTaskStatus? Status = null, TaskPriority? Priority = null,
    Guid? AssigneeId = null, string? Search = null);

public record TaskDto(
    Guid Id, Guid ProjectId, string Title, string? Description,
    TaskType Type, TaskPriority Priority, ProjectTaskStatus Status,
    Guid ReporterId, Guid? AssigneeId, DateTime? DueDate, Guid? ParentTaskId,
    DateTime CreatedAt, DateTime? UpdatedAt);

public record ActivityDto(
    Guid Id, string ActorName, string Action, string? OldValue, string? NewValue, DateTime CreatedAt);

public interface ITaskService
{
    Task<ServiceResult<TaskDto>> CreateAsync(Guid userId, Guid projectId, CreateTaskRequest request);
    Task<ServiceResult<List<TaskDto>>> ListAsync(Guid userId, Guid projectId, TaskFilter filter);
    Task<ServiceResult<TaskDto>> GetAsync(Guid userId, Guid projectId, Guid taskId);
    Task<ServiceResult<TaskDto>> UpdateAsync(Guid userId, Guid projectId, Guid taskId, UpdateTaskRequest request);
    Task<ServiceResult<bool>> DeleteAsync(Guid userId, Guid projectId, Guid taskId);
    Task<ServiceResult<List<ActivityDto>>> ActivityAsync(Guid userId, Guid projectId, Guid taskId);
}
