using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaskFlow.Application.Tasks;

namespace TaskFlow.API.Controllers;

[ApiController]
[Authorize]
[Route("api/projects/{projectId:guid}")]
public class LabelsController(ILabelService labels) : ApiControllerBase
{
    [HttpPost("labels")]
    public async Task<IActionResult> Create(Guid projectId, CreateLabelRequest request) =>
        Map(await labels.CreateAsync(UserId, projectId, request),
            v => StatusCode(StatusCodes.Status201Created, v));

    [HttpGet("labels")]
    public async Task<IActionResult> List(Guid projectId) =>
        Map(await labels.ListAsync(UserId, projectId));

    [HttpDelete("labels/{labelId:guid}")]
    public async Task<IActionResult> Delete(Guid projectId, Guid labelId) =>
        Map(await labels.DeleteAsync(UserId, projectId, labelId), _ => NoContent());

    [HttpGet("tasks/{taskId:guid}/labels")]
    public async Task<IActionResult> TaskLabels(Guid projectId, Guid taskId) =>
        Map(await labels.TaskLabelsAsync(UserId, projectId, taskId));

    [HttpPut("tasks/{taskId:guid}/labels/{labelId:guid}")]
    public async Task<IActionResult> Assign(Guid projectId, Guid taskId, Guid labelId) =>
        Map(await labels.AssignAsync(UserId, projectId, taskId, labelId));

    [HttpDelete("tasks/{taskId:guid}/labels/{labelId:guid}")]
    public async Task<IActionResult> Unassign(Guid projectId, Guid taskId, Guid labelId) =>
        Map(await labels.UnassignAsync(UserId, projectId, taskId, labelId));
}
