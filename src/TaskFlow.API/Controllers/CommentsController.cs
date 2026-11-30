using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaskFlow.Application.Tasks;

namespace TaskFlow.API.Controllers;

[ApiController]
[Authorize]
[Route("api/projects/{projectId:guid}/tasks/{taskId:guid}/comments")]
public class CommentsController(ICommentService comments) : ApiControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Add(Guid projectId, Guid taskId, CreateCommentRequest request) =>
        Map(await comments.AddAsync(UserId, projectId, taskId, request),
            v => StatusCode(StatusCodes.Status201Created, v));

    [HttpGet]
    public async Task<IActionResult> List(Guid projectId, Guid taskId) =>
        Map(await comments.ListAsync(UserId, projectId, taskId));

    [HttpDelete("{commentId:guid}")]
    public async Task<IActionResult> Delete(Guid projectId, Guid taskId, Guid commentId) =>
        Map(await comments.DeleteAsync(UserId, projectId, taskId, commentId), _ => NoContent());
}
