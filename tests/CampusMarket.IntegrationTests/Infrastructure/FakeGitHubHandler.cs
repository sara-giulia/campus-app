using System.Collections.Concurrent;
using System.Net;

namespace CampusMarket.IntegrationTests.Infrastructure;

// Stands in for the GitHub REST API: records every request (with its body, read before the request is disposed)
// and answers with the given status, or throws the given exception (GitHub unreachable). Never calls the network.
public sealed class FakeGitHubHandler : HttpMessageHandler
{
    private readonly ConcurrentQueue<RecordedRequest> _requests = new();

    public HttpStatusCode Status { get; set; } = HttpStatusCode.NoContent;

    public Exception? Exception { get; set; }

    public IReadOnlyList<RecordedRequest> Requests => _requests.ToArray();

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        _requests.Enqueue(new RecordedRequest(request.Method, request.RequestUri!, request.Headers.ToDictionary(
            h => h.Key, h => string.Join(",", h.Value), StringComparer.OrdinalIgnoreCase), body));

        if (Exception is not null)
            throw Exception;

        return new HttpResponseMessage(Status);
    }

    public sealed record RecordedRequest(HttpMethod Method, Uri Uri, Dictionary<string, string> Headers, string? Body);
}
