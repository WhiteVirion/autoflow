using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ServiceApp.Api.Application.Security;
using ServiceApp.Api.Contracts.Reports;
using ServiceApp.Api.Domain.Entities;
using ServiceApp.Api.Infrastructure.Persistence;

namespace ServiceApp.Api.Controllers;

[ApiController]
[Route("api/reports")]
[Authorize(Roles = JwtOptions.ManagerRole)]
public sealed class ReportsController(ServiceAppDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ReportResponse>>> GetAll(CancellationToken cancellationToken)
    {
        var reports = (await db.Reports
                .AsNoTracking()
                .ToListAsync(cancellationToken))
            .OrderByDescending(report => report.ReportDate)
            .Select(report => ReportResponse.FromEntity(report))
            .ToList();

        return Ok(reports);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ReportResponse>> GetById(int id, CancellationToken cancellationToken)
    {
        var report = await db.Reports.AsNoTracking().FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
        return report is null ? NotFound() : Ok(ReportResponse.FromEntity(report));
    }

    [HttpPost]
    public async Task<ActionResult<ReportResponse>> Create(CreateReportRequest command, CancellationToken cancellationToken)
    {
        if (command.ServiceRequestId is not null && !await db.ServiceRequests.AnyAsync(
                request => request.Id == command.ServiceRequestId,
                cancellationToken))
        {
            return BadRequest(new { message = "The referenced service request does not exist." });
        }

        var report = new Report
        {
            EmployeeName = command.EmployeeName.Trim(),
            Services = command.Services.Trim(),
            ReportDate = command.ReportDate ?? DateTimeOffset.UtcNow,
            ServiceRequestId = command.ServiceRequestId
        };

        db.Reports.Add(report);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is Microsoft.Data.Sqlite.SqliteException { SqliteExtendedErrorCode: 787 })
        {
            return BadRequest(new { message = "The referenced service request does not exist." });
        }
        return CreatedAtAction(nameof(GetById), new { id = report.Id }, ReportResponse.FromEntity(report));
    }
}
