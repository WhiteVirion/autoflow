using System.ComponentModel.DataAnnotations;
using ServiceApp.Api.Domain.Entities;

namespace ServiceApp.Api.Contracts.ServiceRequests;

public sealed record CreateServiceRequestRequest(
    [param: Required, StringLength(200)] string ClientName,
    [param: Required, StringLength(2000)] string ProblemDescription,
    [param: Required, StringLength(200)] string Vehicle,
    bool IsUrgent,
    DateTimeOffset? RequestedAt);

public sealed record UpdateServiceRequestRequest(
    [param: Required, StringLength(200)] string ClientName,
    [param: Required, StringLength(2000)] string ProblemDescription,
    [param: Required, StringLength(200)] string Vehicle,
    bool IsUrgent,
    [param: Required] ServiceRequestStatus Status,
    [param: Required] DateTimeOffset RequestedAt);

public sealed record ServiceRequestResponse(
    int Id,
    string ClientName,
    string ProblemDescription,
    string Vehicle,
    DateTimeOffset RequestedAt,
    bool IsUrgent,
    ServiceRequestStatus Status,
    DateTimeOffset CreatedAt)
{
    public static ServiceRequestResponse FromEntity(ServiceRequest request) => new(
        request.Id,
        request.ClientName,
        request.ProblemDescription,
        request.Vehicle,
        request.RequestedAt,
        request.IsUrgent,
        request.Status,
        request.CreatedAt);
}
