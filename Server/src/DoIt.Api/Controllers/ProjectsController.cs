using DoIt.Application.DTOs;
using DoIt.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DoIt.Api.Controllers;

[Authorize]
[Route("api/v1/projects")]
public sealed class ProjectsController(OrganizationService org, TaskService tasks) : ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ProjectDto>>> GetAll(CancellationToken ct) =>
        Ok(await org.GetProjectsAsync(CurrentUserId, ct));

    [HttpGet("{id:guid}/tasks")]
    public async Task<ActionResult<IReadOnlyList<TaskDto>>> GetTasks(Guid id, CancellationToken ct) =>
        Ok(await tasks.GetByProjectAsync(CurrentUserId, id, ct));

    [HttpPost]
    public async Task<ActionResult<ProjectDto>> Create([FromBody] CreateProjectRequest request, CancellationToken ct)
    {
        var project = await org.CreateProjectAsync(CurrentUserId, request, ct);
        return Created($"/api/v1/projects/{project.Id}", project);
    }

    [HttpPatch("{id:guid}")]
    public async Task<ActionResult<ProjectDto>> Update(Guid id, [FromBody] UpdateProjectRequest request, CancellationToken ct) =>
        Ok(await org.UpdateProjectAsync(CurrentUserId, id, request, ct));

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await org.DeleteProjectAsync(CurrentUserId, id, ct);
        return NoContent();
    }
}
