using CampusMarket.Api.Infrastructure.Logging;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace CampusMarket.UnitTests.Infrastructure.Logging;

public class CorrelationIdMiddlewareTests
{
    // Keeps the scopes that are open while the logger is used, to see what the middleware put in them.
    private sealed class ScopeRecordingLogger : ILogger<CorrelationIdMiddleware>
    {
        public List<object?> Scopes { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull
        {
            Scopes.Add(state);
            return null;
        }

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) { }
    }

    [Theory]
    [InlineData("a")]
    [InlineData("test-123")]
    [InlineData("Abc_DEF-0123456789")]
    [InlineData("0123456789012345678901234567890123456789012345678901234567890123")] // exactly 64
    public void Given_ValidValue_When_CheckingIt_Then_IsValid(string value) =>
        CorrelationIdMiddleware.IsValid(value).Should().BeTrue();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("has space")]
    [InlineData("semi;colon")]
    [InlineData("new\nline")]
    [InlineData("a,b")]
    [InlineData("dot.dot")]
    [InlineData("<script>")]
    [InlineData("ăbc")]
    [InlineData("01234567890123456789012345678901234567890123456789012345678901234")] // 65
    public void Given_InvalidValue_When_CheckingIt_Then_IsNotValid(string? value) =>
        CorrelationIdMiddleware.IsValid(value).Should().BeFalse();

    [Fact]
    public void Given_ValidValue_When_Resolving_Then_ReturnsIt() =>
        CorrelationIdMiddleware.Resolve("client-id_1").Should().Be("client-id_1");

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("bad value!")]
    public void Given_MissingOrInvalidValue_When_Resolving_Then_ReturnsNewGuid(string? value)
    {
        var first = CorrelationIdMiddleware.Resolve(value);
        var second = CorrelationIdMiddleware.Resolve(value);

        Guid.TryParse(first, out _).Should().BeTrue();
        first.Should().NotBe(second);
    }

    [Fact]
    public async Task Given_ValidHeader_When_Invoking_Then_TraceIdentifierAndScopeUseIt()
    {
        var logger = new ScopeRecordingLogger();
        var context = new DefaultHttpContext();
        context.Request.Headers[CorrelationIdMiddleware.HeaderName] = "abc-123";
        var middleware = new CorrelationIdMiddleware(_ => Task.CompletedTask, logger);

        await middleware.InvokeAsync(context);

        context.TraceIdentifier.Should().Be("abc-123");
        logger.Scopes.Should().ContainSingle()
            .Which.Should().BeOfType<Dictionary<string, object>>()
            .Which["CorrelationId"].Should().Be("abc-123");
    }

    [Fact]
    public async Task Given_InvalidHeader_When_Invoking_Then_ItIsReplacedByAGuid()
    {
        var context = new DefaultHttpContext();
        context.Request.Headers[CorrelationIdMiddleware.HeaderName] = "bad value!";
        var middleware = new CorrelationIdMiddleware(_ => Task.CompletedTask, new ScopeRecordingLogger());

        await middleware.InvokeAsync(context);

        Guid.TryParse(context.TraceIdentifier, out _).Should().BeTrue();
    }

    [Fact]
    public async Task Given_TwoHeaderValues_When_Invoking_Then_ItIsReplacedByAGuid()
    {
        var context = new DefaultHttpContext();
        context.Request.Headers[CorrelationIdMiddleware.HeaderName] = new[] { "one", "two" };
        var middleware = new CorrelationIdMiddleware(_ => Task.CompletedTask, new ScopeRecordingLogger());

        await middleware.InvokeAsync(context);

        Guid.TryParse(context.TraceIdentifier, out _).Should().BeTrue();
    }
}
