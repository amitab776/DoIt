using DoIt.Application.DTOs;
using DoIt.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DoIt.Api.Controllers;

[Authorize]
[Route("api/v1/tasks")]
public sealed class TasksController(TaskService tasks) : ApiControllerBase
{
    [HttpPost("quick-add")]
    public async Task<ActionResult<TaskDto>> QuickAdd([FromBody] QuickAddRequest request, CancellationToken ct)
    {
        var created = await tasks.QuickAddAsync(CurrentUserId, RequestTimeZone, request, ct);
        return Created($"/api/v1/tasks/{created.Id}", created);
    }

    [HttpPost]
    public async Task<ActionResult<TaskDto>> Create([FromBody] CreateTaskRequest request, CancellationToken ct)
    {
        var created = await tasks.CreateAsync(CurrentUserId, RequestTimeZone, request, ct);
        return Created($"/api/v1/tasks/{created.Id}", created);
    }

    [HttpPatch("{id:guid}")]
    public async Task<ActionResult<TaskDto>> Update(Guid id, [FromBody] UpdateTaskRequest request, CancellationToken ct) =>
        Ok(await tasks.UpdateAsync(CurrentUserId, id, RequestTimeZone, request, ct));

    [HttpPost("{id:guid}/complete")]
    public async Task<ActionResult<TaskMutationResponse>> Complete(Guid id, CancellationToken ct) =>
        Ok(await tasks.CompleteAsync(CurrentUserId, id, RequestTimeZone, ct));

    [HttpPost("{id:guid}/reopen")]
    public async Task<ActionResult<TaskDto>> Reopen(Guid id, CancellationToken ct) =>
        Ok(await tasks.ReopenAsync(CurrentUserId, id, ct));

    [HttpPost("{id:guid}/reschedule")]
    public async Task<ActionResult<TaskMutationResponse>> Reschedule(
        Guid id,
        [FromBody] RescheduleTaskRequest request,
        CancellationToken ct) =>
        Ok(await tasks.RescheduleAsync(CurrentUserId, id, RequestTimeZone, request, ct));

    [HttpPost("bulk-reschedule")]
    public async Task<ActionResult<BulkRescheduleResponse>> BulkReschedule(
        [FromBody] BulkRescheduleRequest request,
        CancellationToken ct) =>
        Ok(await tasks.BulkRescheduleAsync(CurrentUserId, RequestTimeZone, request, ct));

    [HttpDelete("{id:guid}")]
    public async Task<ActionResult<DeleteTaskResponse>> Delete(Guid id, CancellationToken ct) =>
        Ok(await tasks.DeleteAsync(CurrentUserId, id, ct));

    [HttpGet("search")]
    public async Task<ActionResult<IReadOnlyList<TaskDto>>> Search([FromQuery] string? q, CancellationToken ct) =>
        Ok(await tasks.SearchAsync(CurrentUserId, q ?? string.Empty, ct));
}
