using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using TaskFlow.Application.Common;
using TaskFlow.Application.Projects;

namespace TaskFlow.API.Realtime;

[Authorize]
public class BoardHub(IProjectService projects) : Hub
{
    public static string Group(Guid projectId) => $"project:{projectId}";

    public async Task JoinProject(Guid projectId)
    {
        var userId = Guid.Parse(Context.User!.FindFirst("sub")!.Value);
        var result = await projects.GetAsync(userId, projectId);
        if (result.Status != ServiceStatus.Ok) throw new HubException("Project not found.");
        await Groups.AddToGroupAsync(Context.ConnectionId, Group(projectId));
    }

    public Task LeaveProject(Guid projectId) =>
        Groups.RemoveFromGroupAsync(Context.ConnectionId, Group(projectId));
}
