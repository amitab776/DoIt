using DoIt.Application.DTOs;
using DoIt.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DoIt.Api.Controllers;

[Authorize]
[Route("api/v1/undo")]
public sealed class UndoController(TaskService tasks) : ApiControllerBase
{
    [HttpPost("{actionId:guid}")]
    public async Task<ActionResult<TaskDto>> Undo(Guid actionId, CancellationToken ct) =>
        Ok(await tasks.UndoAsync(CurrentUserId, actionId, ct));
}
