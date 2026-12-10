namespace CampusMarket.IntegrationTests.Infrastructure;

// The ProblemDetails fields the tests read. Detail is null when the API does not write it.
public sealed record ProblemResponse(int Status, string Title, string Instance, string Code, string TraceId, string? Detail = null);
