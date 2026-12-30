using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ServiceApp.Api.Contracts;
using ServiceApp.Api.Infrastructure.Persistence;

namespace ServiceApp.Api.Controllers;

[ApiController]
[Route("api/status")]
public sealed class StatusController(ServiceAppDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<StatusResponse>> Get(CancellationToken cancellationToken)
    {
        var database = await db.Database.CanConnectAsync(cancellationToken) ? "ok" : "unavailable";
        return Ok(new StatusResponse("ok", database, DateTimeOffset.UtcNow));
    }
}
