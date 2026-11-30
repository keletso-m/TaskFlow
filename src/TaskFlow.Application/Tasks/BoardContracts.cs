using TaskFlow.Application.Common;
using TaskFlow.Core.Enums;

namespace TaskFlow.Application.Tasks;

public record MoveTaskRequest(ProjectTaskStatus Status, int Index = 0);

public record BoardCardDto(
    Guid Id, string Title, TaskType Type, TaskPriority Priority, ProjectTaskStatus Status,
    Guid? AssigneeId, Guid? ParentTaskId, DateTime? DueDate, double Position, List<LabelDto> Labels);

public record BoardColumnDto(ProjectTaskStatus Status, List<BoardCardDto> Tasks);
public record BoardDto(Guid ProjectId, List<BoardColumnDto> Columns);

public interface IBoardService
{
    Task<ServiceResult<BoardDto>> GetAsync(Guid userId, Guid projectId, Guid? assigneeId);
    Task<ServiceResult<BoardDto>> MoveAsync(Guid userId, Guid projectId, Guid taskId, MoveTaskRequest request);
}

public interface IBoardNotifier
{
    Task NotifyAsync(Guid projectId, string type, Guid taskId, Guid actorId);
}
