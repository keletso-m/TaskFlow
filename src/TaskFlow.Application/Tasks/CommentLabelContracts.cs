using TaskFlow.Application.Common;

namespace TaskFlow.Application.Tasks;

public record CreateCommentRequest(string Body);
public record CommentDto(Guid Id, Guid TaskId, Guid AuthorId, string AuthorName, string Body, DateTime CreatedAt);

public record CreateLabelRequest(string Name, string? Color = null);
public record LabelDto(Guid Id, string Name, string Color);

public interface ICommentService
{
    Task<ServiceResult<CommentDto>> AddAsync(Guid userId, Guid projectId, Guid taskId, CreateCommentRequest request);
    Task<ServiceResult<List<CommentDto>>> ListAsync(Guid userId, Guid projectId, Guid taskId);
    Task<ServiceResult<bool>> DeleteAsync(Guid userId, Guid projectId, Guid taskId, Guid commentId);
}

public interface ILabelService
{
    Task<ServiceResult<LabelDto>> CreateAsync(Guid userId, Guid projectId, CreateLabelRequest request);
    Task<ServiceResult<List<LabelDto>>> ListAsync(Guid userId, Guid projectId);
    Task<ServiceResult<bool>> DeleteAsync(Guid userId, Guid projectId, Guid labelId);
    Task<ServiceResult<List<LabelDto>>> TaskLabelsAsync(Guid userId, Guid projectId, Guid taskId);
    Task<ServiceResult<List<LabelDto>>> AssignAsync(Guid userId, Guid projectId, Guid taskId, Guid labelId);
    Task<ServiceResult<List<LabelDto>>> UnassignAsync(Guid userId, Guid projectId, Guid taskId, Guid labelId);
}
