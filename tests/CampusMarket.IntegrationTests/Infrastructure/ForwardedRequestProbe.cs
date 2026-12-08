using System.Collections.Concurrent;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;

namespace CampusMarket.IntegrationTests.Infrastructure;

// Records the client IP and scheme every request ends with, after UseForwardedHeaders changed them.
// It wraps the whole pipeline (a startup filter runs before Program's middleware), so it reads them once the request is done.
public sealed class ForwardedRequestProbe : IStartupFilter
{
    private readonly ConcurrentQueue<ForwardedRequest> _requests = new();

    public IReadOnlyCollection<ForwardedRequest> Requests => _requests;

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use(async (context, nextMiddleware) =>
        {
            await nextMiddleware(context);
            _requests.Enqueue(new ForwardedRequest(context.Connection.RemoteIpAddress?.ToString(), context.Request.Scheme));
        });

        next(app);
    };
}

// What the app saw as the caller of one request.
public sealed record ForwardedRequest(string? RemoteIp, string Scheme);
