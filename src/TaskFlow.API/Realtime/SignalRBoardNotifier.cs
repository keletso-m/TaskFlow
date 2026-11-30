using Microsoft.AspNetCore.SignalR;
using TaskFlow.Application.Tasks;

namespace TaskFlow.API.Realtime;

public class SignalRBoardNotifier(IHubContext<BoardHub> hub) : IBoardNotifier
{
    public Task NotifyAsync(Guid projectId, string type, Guid taskId, Guid actorId) =>
        hub.Clients.Group(BoardHub.Group(projectId)).SendAsync("BoardChanged", new { type, taskId, actorId });
}
