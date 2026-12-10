using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CampusMarket.Api.Infrastructure.ErrorHandling;

// Turns every exception that no handler caught into a ProblemDetails response.
// Expected errors never get here: handlers return them as Result.
public sealed class GlobalExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        // The client went away (the browser aborted the fetch: a new search typed, the page left): nothing
        // failed on the server, so it is 499 "client closed request", not a 500, and nobody reads a body.
        if (exception is OperationCanceledException && httpContext.RequestAborted.IsCancellationRequested)
        {
            if (logger.IsEnabled(LogLevel.Debug))
                logger.LogDebug("Request on {Path} was aborted by the client", httpContext.Request.Path);
            httpContext.Response.StatusCode = StatusCodes.Status499ClientClosedRequest;
            return true;
        }

        var (status, code, detail) = exception switch
        {
            DbUpdateConcurrencyException => (
                StatusCodes.Status409Conflict,
                "Concurrency.Conflict",
                "The data was changed by another request at the same time. Load it again and retry."),
            BadHttpRequestException badRequest => (
                badRequest.StatusCode,
                "Request.Invalid",
                "The request is not valid. Check the JSON body, the route and the query parameters."),
            _ => (
                StatusCodes.Status500InternalServerError,
                "Server.Error",
                "An unexpected error occurred.")
        };

        if (status >= StatusCodes.Status500InternalServerError)
            logger.LogError(exception, "Unhandled exception on {Path}", httpContext.Request.Path);
        else
            logger.LogWarning(exception, "Request on {Path} failed with {Status}", httpContext.Request.Path, status);

        httpContext.Response.StatusCode = status;

        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = new ProblemDetails
            {
                Status = status,
                // A fixed title on the 500, so nothing about the exception can leak through it. The 4xx
                // branches keep ASP.NET's default title for their status.
                Title = status == StatusCodes.Status500InternalServerError ? "Internal Server Error" : null,
                Detail = detail,
                Extensions = { ["code"] = code }
            }
        });
    }
}