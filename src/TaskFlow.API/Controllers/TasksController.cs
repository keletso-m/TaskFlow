using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaskFlow.Application.Tasks;

namespace TaskFlow.API.Controllers;

[ApiController]
[Authorize]
[Route("api/projects/{projectId:guid}/tasks")]
public class TasksController(ITaskService tasks) : ApiControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Create(Guid projectId, CreateTaskRequest request) =>
        Map(await tasks.CreateAsync(UserId, projectId, request),
            v => CreatedAtAction(nameof(Get), new { projectId, taskId = v.Id }, v));

    [HttpGet]
    public async Task<IActionResult> List(Guid projectId, [FromQuery] TaskFilter filter) =>
        Map(await tasks.ListAsync(UserId, projectId, filter));

    [HttpGet("{taskId:guid}")]
    public async Task<IActionResult> Get(Guid projectId, Guid taskId) =>
        Map(await tasks.GetAsync(UserId, projectId, taskId));

    [HttpPut("{taskId:guid}")]
    public async Task<IActionResult> Update(Guid projectId, Guid taskId, UpdateTaskRequest request) =>
        Map(await tasks.UpdateAsync(UserId, projectId, taskId, request));

    [HttpDelete("{taskId:guid}")]
    public async Task<IActionResult> Delete(Guid projectId, Guid taskId) =>
        Map(await tasks.DeleteAsync(UserId, projectId, taskId), _ => NoContent());

    [HttpGet("{taskId:guid}/activity")]
    public async Task<IActionResult> Activity(Guid projectId, Guid taskId) =>
        Map(await tasks.ActivityAsync(UserId, projectId, taskId));
}
