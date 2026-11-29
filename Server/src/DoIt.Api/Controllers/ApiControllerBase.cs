using System.Security.Claims;
using DoIt.Domain.Exceptions;
using Microsoft.AspNetCore.Mvc;

namespace DoIt.Api.Controllers;

[ApiController]
public abstract class ApiControllerBase : ControllerBase
{
    protected Guid CurrentUserId
    {
        get
        {
            var raw = User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
            return Guid.TryParse(raw, out var id)
                ? id
                : throw new UnauthorizedDomainException("Invalid user token.");
        }
    }

    protected string RequestTimeZone
    {
        get
        {
            var header = Request.Headers["X-Timezone"].FirstOrDefault();
            return string.IsNullOrWhiteSpace(header) ? "UTC" : header.Trim();
        }
    }
}
