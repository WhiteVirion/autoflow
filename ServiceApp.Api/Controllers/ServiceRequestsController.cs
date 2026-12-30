using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ServiceApp.Api.Application.Security;
using Microsoft.EntityFrameworkCore;
using ServiceApp.Api.Contracts.ServiceRequests;
using ServiceApp.Api.Domain.Entities;
using ServiceApp.Api.Infrastructure.Persistence;

namespace ServiceApp.Api.Controllers;

[ApiController]
[Route("api/service-requests")]
public sealed class ServiceRequestsController(ServiceAppDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ServiceRequestResponse>>> GetAll(CancellationToken cancellationToken)
    {
        var requests = (await db.ServiceRequests
                .AsNoTracking()
                .ToListAsync(cancellationToken))
            .OrderByDescending(request => request.IsUrgent)
            .ThenByDescending(request => request.RequestedAt)
            .Select(request => ServiceRequestResponse.FromEntity(request))
            .ToList();

        return Ok(requests);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ServiceRequestResponse>> GetById(int id, CancellationToken cancellationToken)
    {
        var request = await db.ServiceRequests.AsNoTracking().FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
        return request is null ? NotFound() : Ok(ServiceRequestResponse.FromEntity(request));
    }

    [HttpPost]
    public async Task<ActionResult<ServiceRequestResponse>> Create(
        CreateServiceRequestRequest command,
        CancellationToken cancellationToken)
    {
        var request = new ServiceRequest
        {
            ClientName = command.ClientName.Trim(),
            ProblemDescription = command.ProblemDescription.Trim(),
            Vehicle = command.Vehicle.Trim(),
            RequestedAt = command.RequestedAt ?? DateTimeOffset.UtcNow,
            IsUrgent = command.IsUrgent,
            CreatedAt = DateTimeOffset.UtcNow,
            Status = ServiceRequestStatus.New
        };

        db.ServiceRequests.Add(request);
        await db.SaveChangesAsync(cancellationToken);

        return CreatedAtAction(nameof(GetById), new { id = request.Id }, ServiceRequestResponse.FromEntity(request));
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = JwtOptions.ManagerRole)]
    public async Task<ActionResult<ServiceRequestResponse>> Update(
        int id,
        UpdateServiceRequestRequest command,
        CancellationToken cancellationToken)
    {
        var request = await db.ServiceRequests.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (request is null)
        {
            return NotFound();
        }

        request.ClientName = command.ClientName.Trim();
        request.ProblemDescription = command.ProblemDescription.Trim();
        request.Vehicle = command.Vehicle.Trim();
        request.RequestedAt = command.RequestedAt;
        request.IsUrgent = command.IsUrgent;
        request.Status = command.Status;

        await db.SaveChangesAsync(cancellationToken);
        return Ok(ServiceRequestResponse.FromEntity(request));
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = JwtOptions.ManagerRole)]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var request = await db.ServiceRequests.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (request is null)
        {
            return NotFound();
        }

        if (await db.Reports.AnyAsync(report => report.ServiceRequestId == id, cancellationToken))
        {
            return Conflict(new { message = "The service request has linked reports." });
        }

        db.ServiceRequests.Remove(request);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is Microsoft.Data.Sqlite.SqliteException { SqliteExtendedErrorCode: 787 })
        {
            return Conflict(new { message = "The service request has linked reports." });
        }
        return NoContent();
    }
}
