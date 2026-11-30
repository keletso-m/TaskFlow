using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaskFlow.Application.Tasks;

namespace TaskFlow.API.Controllers;

[ApiController]
[Authorize]
[Route("api/projects/{projectId:guid}")]
public class BoardController(IBoardService board) : ApiControllerBase
{
    [HttpGet("board")]
    public async Task<IActionResult> Get(Guid projectId, [FromQuery] Guid? assigneeId) =>
        Map(await board.GetAsync(UserId, projectId, assigneeId));

    [HttpPost("tasks/{taskId:guid}/move")]
    public async Task<IActionResult> Move(Guid projectId, Guid taskId, MoveTaskRequest request) =>
        Map(await board.MoveAsync(UserId, projectId, taskId, request));
}
