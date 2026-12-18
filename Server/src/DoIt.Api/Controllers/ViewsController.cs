using DoIt.Application.DTOs;
using DoIt.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DoIt.Api.Controllers;

[Authorize]
[Route("api/v1/views")]
public sealed class ViewsController(TaskService tasks) : ApiControllerBase
{
    [HttpGet("today")]
    public async Task<ActionResult<TodayViewResponse>> Today(CancellationToken ct) =>
        Ok(await tasks.GetTodayAsync(CurrentUserId, RequestTimeZone, ct));

    [HttpGet("upcoming")]
    public async Task<ActionResult<UpcomingViewResponse>> Upcoming([FromQuery] int? days, CancellationToken ct) =>
        Ok(await tasks.GetUpcomingAsync(CurrentUserId, RequestTimeZone, days ?? 14, ct));

    [HttpGet("inbox")]
    public async Task<ActionResult<IReadOnlyList<TaskDto>>> Inbox(CancellationToken ct) =>
        Ok(await tasks.GetInboxAsync(CurrentUserId, ct));

    [HttpGet("completed")]
    public async Task<ActionResult<IReadOnlyList<TaskDto>>> Completed([FromQuery] int? limit, CancellationToken ct) =>
        Ok(await tasks.GetCompletedAsync(CurrentUserId, limit ?? 50, ct));
}
