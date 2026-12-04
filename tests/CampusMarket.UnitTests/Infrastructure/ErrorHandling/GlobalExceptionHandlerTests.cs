using CampusMarket.Api.Infrastructure.ErrorHandling;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;

namespace CampusMarket.UnitTests.Infrastructure.ErrorHandling;

public class GlobalExceptionHandlerTests
{
    // Records whether a ProblemDetails body was written.
    private sealed class FakeProblemDetailsService : IProblemDetailsService
    {
        public int Writes { get; private set; }

        public ValueTask WriteAsync(ProblemDetailsContext context)
        {
            Writes++;
            return ValueTask.CompletedTask;
        }

        public ValueTask<bool> TryWriteAsync(ProblemDetailsContext context)
        {
            Writes++;
            return ValueTask.FromResult(true);
        }
    }

    private static (GlobalExceptionHandler Handler, FakeProblemDetailsService Problems) Build()
    {
        var problems = new FakeProblemDetailsService();
        return (new GlobalExceptionHandler(problems, NullLogger<GlobalExceptionHandler>.Instance), problems);
    }

    [Fact]
    public async Task Given_RequestAbortedByClient_When_HandlingOperationCanceled_Then_Returns499WithoutBody()
    {
        var (handler, problems) = Build();
        using var aborted = new CancellationTokenSource();
        await aborted.CancelAsync();
        var context = new DefaultHttpContext { RequestAborted = aborted.Token };

        var handled = await handler.TryHandleAsync(context, new OperationCanceledException(aborted.Token), CancellationToken.None);

        handled.Should().BeTrue();
        context.Response.StatusCode.Should().Be(StatusCodes.Status499ClientClosedRequest);
        problems.Writes.Should().Be(0);
    }

    [Fact]
    public async Task Given_RequestStillOpen_When_HandlingOperationCanceled_Then_Returns500()
    {
        var (handler, problems) = Build();
        var context = new DefaultHttpContext();

        var handled = await handler.TryHandleAsync(context, new OperationCanceledException(), CancellationToken.None);

        handled.Should().BeTrue();
        context.Response.StatusCode.Should().Be(StatusCodes.Status500InternalServerError);
        problems.Writes.Should().Be(1);
    }
}
