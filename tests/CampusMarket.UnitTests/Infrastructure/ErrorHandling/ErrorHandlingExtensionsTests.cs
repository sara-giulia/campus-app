using CampusMarket.Api.Infrastructure.ErrorHandling;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace CampusMarket.UnitTests.Infrastructure.ErrorHandling;

public class ErrorHandlingExtensionsTests
{
    [Fact]
    public void Given_ProblemDetailsWithDefaultTraceId_When_Customizing_Then_TraceIdIsTheCorrelationId()
    {
        // Arrange
        using var provider = new ServiceCollection().AddCampusMarketErrorHandling().BuildServiceProvider();
        var options = provider.GetRequiredService<IOptions<ProblemDetailsOptions>>().Value;
        var httpContext = new DefaultHttpContext { TraceIdentifier = "corr-1" };
        httpContext.Request.Path = "/api/v1/x";
        var problem = new ProblemDetails { Status = StatusCodes.Status404NotFound };
        problem.Extensions["traceId"] = "00-activity-id-01"; // what ASP.NET adds before the callback
        var context = new ProblemDetailsContext { HttpContext = httpContext, ProblemDetails = problem };

        // Act
        options.CustomizeProblemDetails!(context);

        // Assert
        problem.Extensions["traceId"].Should().Be("corr-1");
        problem.Extensions["code"].Should().Be("Route.NotFound");
        problem.Instance.Should().Be("/api/v1/x");
    }
}
