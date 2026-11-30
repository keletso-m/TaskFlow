using Microsoft.AspNetCore.Mvc;
using TaskFlow.Application.Common;

namespace TaskFlow.API.Controllers;

public abstract class ApiControllerBase : ControllerBase
{
    protected Guid UserId => Guid.Parse(User.FindFirst("sub")!.Value);

    protected IActionResult Map<T>(ServiceResult<T> r, Func<T, IActionResult>? ok = null) => r.Status switch
    {
        ServiceStatus.Ok => ok is null ? Ok(r.Value) : ok(r.Value!),
        ServiceStatus.NotFound => NotFound(new { error = r.Error }),
        ServiceStatus.Forbidden => StatusCode(StatusCodes.Status403Forbidden, new { error = r.Error }),
        _ => BadRequest(new { error = r.Error })
    };
}
