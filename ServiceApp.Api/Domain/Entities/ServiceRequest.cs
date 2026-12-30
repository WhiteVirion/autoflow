namespace ServiceApp.Api.Domain.Entities;

public sealed class ServiceRequest
{
    public int Id { get; set; }
    public string ClientName { get; set; } = string.Empty;
    public string ProblemDescription { get; set; } = string.Empty;
    public string Vehicle { get; set; } = string.Empty;
    public DateTimeOffset RequestedAt { get; set; }
    public bool IsUrgent { get; set; }
    public ServiceRequestStatus Status { get; set; } = ServiceRequestStatus.New;
    public DateTimeOffset CreatedAt { get; set; }
}

public enum ServiceRequestStatus
{
    New = 0,
    InProgress = 1,
    Completed = 2,
    Cancelled = 3
}
