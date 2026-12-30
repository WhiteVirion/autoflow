namespace ServiceApp.Api.Domain.Entities;

public sealed class Report
{
    public int Id { get; set; }
    public string EmployeeName { get; set; } = string.Empty;
    public string Services { get; set; } = string.Empty;
    public DateTimeOffset ReportDate { get; set; }
    public int? ServiceRequestId { get; set; }
}
