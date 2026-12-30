namespace ServiceApp.Api.Contracts;

public sealed record StatusResponse(string Status, string Database, DateTimeOffset UtcTime);
