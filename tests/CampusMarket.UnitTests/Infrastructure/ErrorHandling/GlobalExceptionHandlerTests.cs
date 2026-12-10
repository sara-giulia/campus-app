using CampusMarket.Api.Infrastructure.ErrorHandling;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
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

        public ProblemDetailsContext? LastContext { get; private set; }

        public ValueTask<bool> TryWriteAsync(ProblemDetailsContext context)
        {
            Writes++;
            LastContext = context;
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

    [Fact]
    public async Task Given_UnexpectedException_When_Handling_Then_500HasFixedTitleAndGenericDetail()
    {
        var (handler, problems) = Build();
        var context = new DefaultHttpContext();
        var exception = new InvalidOperationException("Connection string Host=db;Password=secret failed");

        var handled = await handler.TryHandleAsync(context, exception, CancellationToken.None);

        handled.Should().BeTrue();
        var details = problems.LastContext!.ProblemDetails;
        details.Status.Should().Be(StatusCodes.Status500InternalServerError);
        details.Title.Should().Be("Internal Server Error");
        details.Detail.Should().Be("An unexpected error occurred.");
        details.Detail.Should().NotContain(exception.Message);
        details.Title.Should().NotContain(exception.Message);
        details.Extensions.Should().ContainKey("code").WhoseValue.Should().Be("Server.Error");
    }

    [Fact]
    public async Task Given_BadHttpRequest_When_Handling_Then_4xxKeepsDefaultTitle()
    {
        var (handler, problems) = Build();
        var context = new DefaultHttpContext();

        var handled = await handler.TryHandleAsync(
            context, new BadHttpRequestException("Bad JSON", StatusCodes.Status400BadRequest), CancellationToken.None);

        handled.Should().BeTrue();
        var details = problems.LastContext!.ProblemDetails;
        details.Status.Should().Be(StatusCodes.Status400BadRequest);
        details.Title.Should().BeNull();
        details.Extensions.Should().ContainKey("code").WhoseValue.Should().Be("Request.Invalid");
    }

    [Fact]
    public async Task Given_ConcurrencyConflict_When_Handling_Then_Returns409WithDefaultTitle()
    {
        var (handler, problems) = Build();
        var context = new DefaultHttpContext();

        var handled = await handler.TryHandleAsync(
            context, new DbUpdateConcurrencyException("Row version changed"), CancellationToken.None);

        handled.Should().BeTrue();
        context.Response.StatusCode.Should().Be(StatusCodes.Status409Conflict);
        var details = problems.LastContext!.ProblemDetails;
        details.Status.Should().Be(StatusCodes.Status409Conflict);
        details.Title.Should().BeNull();
        details.Detail.Should().Be("The data was changed by another request at the same time. Load it again and retry.");
        details.Extensions.Should().ContainKey("code").WhoseValue.Should().Be("Concurrency.Conflict");
    }

    // A logger with every level enabled that keeps the level of each entry.
    private sealed class RecordingLogger : ILogger<GlobalExceptionHandler>
    {
        public List<LogLevel> Levels { get; } = new();

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => Levels.Add(logLevel);
    }

    [Fact]
    public async Task Given_DebugLoggingEnabled_When_RequestAbortedByClient_Then_LogsAtDebugOnly()
    {
        var logger = new RecordingLogger();
        var handler = new GlobalExceptionHandler(new FakeProblemDetailsService(), logger);
        using var aborted = new CancellationTokenSource();
        await aborted.CancelAsync();
        var context = new DefaultHttpContext { RequestAborted = aborted.Token };

        var handled = await handler.TryHandleAsync(context, new OperationCanceledException(aborted.Token), CancellationToken.None);

        handled.Should().BeTrue();
        logger.Levels.Should().Equal(LogLevel.Debug);
    }
}
