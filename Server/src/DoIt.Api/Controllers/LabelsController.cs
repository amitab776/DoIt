using DoIt.Application.DTOs;
using DoIt.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DoIt.Api.Controllers;

[Authorize]
[Route("api/v1/labels")]
public sealed class LabelsController(OrganizationService org, TaskService tasks) : ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<LabelDto>>> GetAll(CancellationToken ct) =>
        Ok(await org.GetLabelsAsync(CurrentUserId, ct));

    [HttpGet("{id:guid}/tasks")]
    public async Task<ActionResult<IReadOnlyList<TaskDto>>> GetTasks(Guid id, CancellationToken ct) =>
        Ok(await tasks.GetByLabelAsync(CurrentUserId, id, ct));

    [HttpPost]
    public async Task<ActionResult<LabelDto>> Create([FromBody] CreateLabelRequest request, CancellationToken ct)
    {
        var label = await org.CreateLabelAsync(CurrentUserId, request, ct);
        return Created($"/api/v1/labels/{label.Id}", label);
    }

    [HttpPatch("{id:guid}")]
    public async Task<ActionResult<LabelDto>> Update(Guid id, [FromBody] UpdateLabelRequest request, CancellationToken ct) =>
        Ok(await org.UpdateLabelAsync(CurrentUserId, id, request, ct));

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await org.DeleteLabelAsync(CurrentUserId, id, ct);
        return NoContent();
    }
}
