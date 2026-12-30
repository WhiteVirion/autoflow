using System.ComponentModel.DataAnnotations;
using ServiceApp.Api.Domain.Entities;

namespace ServiceApp.Api.Contracts.Reports;

public sealed record CreateReportRequest(
    [param: Required, StringLength(200)] string EmployeeName,
    [param: Required, StringLength(4000)] string Services,
    DateTimeOffset? ReportDate,
    int? ServiceRequestId);

public sealed record ReportResponse(
    int Id,
    string EmployeeName,
    string Services,
    DateTimeOffset ReportDate,
    int? ServiceRequestId)
{
    public static ReportResponse FromEntity(Report report) => new(
        report.Id,
        report.EmployeeName,
        report.Services,
        report.ReportDate,
        report.ServiceRequestId);
}
