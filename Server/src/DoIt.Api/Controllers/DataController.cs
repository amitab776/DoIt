using DoIt.Application.DTOs;
using DoIt.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DoIt.Api.Controllers;

[Authorize]
[Route("api/v1")]
public sealed class DataController(ExportImportService exportImport) : ApiControllerBase
{
    [HttpGet("export")]
    public async Task<ActionResult<DoItExportDto>> Export(CancellationToken ct) =>
        Ok(await exportImport.ExportAsync(CurrentUserId, ct));

    [HttpPost("import")]
    public async Task<ActionResult<ImportResultDto>> Import([FromBody] DoItExportDto payload, CancellationToken ct) =>
        Ok(await exportImport.ImportAsync(CurrentUserId, payload, ct));
}
