using CampusMarket.Api.Common.Http;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;

namespace CampusMarket.UnitTests.Common.Http;

public class RefreshTokenCookieTests
{
    private static DefaultHttpContext Context(string environment)
    {
        var services = new ServiceCollection()
            .AddSingleton<IHostEnvironment>(new HostingEnvironment { EnvironmentName = environment })
            .BuildServiceProvider();
        return new DefaultHttpContext { RequestServices = services };
    }

    private static string SetCookie(HttpContext context) =>
        context.Response.Headers.SetCookie.Should().ContainSingle().Subject!;

    [Theory]
    [InlineData("Production", true)]
    [InlineData("Staging", true)]
    [InlineData("Development", false)]
    public void Given_Environment_When_Appending_Then_SetsTheCookieAndSecureOutsideDevelopment(string environment, bool secure)
    {
        var context = Context(environment);

        RefreshTokenCookie.Append(context, "ABC123");

        var cookie = SetCookie(context);
        cookie.Should().StartWith("campusmarket_refresh=ABC123;")
            .And.Contain("max-age=604800")
            .And.Contain("path=/api/v1/auth")
            .And.Contain("samesite=strict")
            .And.Contain("httponly");
        cookie.Contains("secure").Should().Be(secure);
    }

    [Fact]
    public void Given_AnyRequest_When_Deleting_Then_ExpiresTheCookieOnTheSamePath()
    {
        var context = Context("Production");

        RefreshTokenCookie.Delete(context);

        SetCookie(context).Should().StartWith("campusmarket_refresh=;")
            .And.Contain("expires=Thu, 01 Jan 1970")
            .And.Contain("path=/api/v1/auth")
            .And.Contain("secure")
            .And.Contain("samesite=strict")
            .And.Contain("httponly");
    }

    [Theory]
    [InlineData(true, "campusmarket_refresh=ABC123", "ABC123")]
    [InlineData(true, null, "")]
    [InlineData(true, "other=ABC123", "")]
    [InlineData(false, "campusmarket_refresh=ABC123", "")]
    public void Given_HeaderAndCookie_When_Reading_Then_ReturnsTheTokenOnlyWithBoth(
        bool guardHeader, string? cookie, string expected)
    {
        var context = new DefaultHttpContext();
        if (guardHeader)
            context.Request.Headers[RefreshTokenCookie.GuardHeader] = "1";
        if (cookie is not null)
            context.Request.Headers.Cookie = cookie;

        RefreshTokenCookie.Read(context.Request).Should().Be(expected);
        RefreshTokenCookie.HasGuardHeader(context.Request).Should().Be(guardHeader);
    }
}
