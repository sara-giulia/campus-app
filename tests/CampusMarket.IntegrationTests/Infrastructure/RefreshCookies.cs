using CampusMarket.Api.Common.Http;
using CampusMarket.Api.Domain.Members;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Net.Http.Headers;

namespace CampusMarket.IntegrationTests.Infrastructure;

// The refresh token travels in the campusmarket_refresh cookie (RefreshTokenCookie).
public static class RefreshCookies
{
    // For a test that chooses which token to send: with a cookie jar the client would send its own cookie too.
    public static HttpClient CreateCookielessClient(this WebApplicationFactory<Program> factory) =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

    // POST /auth/refresh or /auth/logout as the SPA sends it: no body, the guard header, the cookie.
    // token null: the client's own cookie jar (or no cookie at all).
    public static async Task<HttpResponseMessage> PostAuthAsync(
        this HttpClient client, string url, string? token = null, bool guardHeader = true)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, url);
        if (guardHeader)
            request.Headers.Add(RefreshTokenCookie.GuardHeader, "1");
        if (token is not null)
            request.Headers.Add(HeaderNames.Cookie, $"{RefreshTokenCookie.Name}={token}");
        return await client.SendAsync(request);
    }

    public static SetCookieHeaderValue? FindRefreshCookie(this HttpResponseMessage response) =>
        response.Headers.TryGetValues(HeaderNames.SetCookie, out var values)
            ? SetCookieHeaderValue.ParseList(values.ToList())
                .SingleOrDefault(cookie => cookie.Name == RefreshTokenCookie.Name)
            : null;

    // Checks the attributes of a newly issued cookie and returns the plain refresh token in it.
    public static string ShouldSetRefreshCookie(this HttpResponseMessage response, bool secure = false)
    {
        var cookie = response.FindRefreshCookie();
        cookie.Should().NotBeNull();
        cookie!.Value.Value.Should().NotBeNullOrWhiteSpace();
        cookie.HttpOnly.Should().BeTrue();
        cookie.Secure.Should().Be(secure);
        cookie.SameSite.Should().Be(Microsoft.Net.Http.Headers.SameSiteMode.Strict);
        cookie.Path.Value.Should().Be("/api/v1/auth");
        cookie.MaxAge.Should().Be(RefreshToken.Lifetime);
        cookie.Domain.HasValue.Should().BeFalse();
        return cookie.Value.Value!;
    }

    public static void ShouldClearRefreshCookie(this HttpResponseMessage response)
    {
        var cookie = response.FindRefreshCookie();
        cookie.Should().NotBeNull();
        cookie!.Value.Value.Should().BeNullOrEmpty();
        cookie.Expires.Should().BeBefore(DateTimeOffset.UtcNow);
        cookie.Path.Value.Should().Be("/api/v1/auth");
    }

    // The JSON of a response that issued a token has neither the field nor the value.
    public static async Task ShouldNotExposeAsync(this HttpResponseMessage response, string refreshToken)
    {
        var json = await response.Content.ReadAsStringAsync();
        json.Should().NotContainEquivalentOf("refreshToken").And.NotContain(refreshToken);
    }
}
