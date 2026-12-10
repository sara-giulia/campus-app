using System.Net;
using System.Net.Http.Json;
using CampusMarket.Api.Domain.Categories;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Features.Auth.Login;
using CampusMarket.Api.Infrastructure.Auth;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CampusMarket.IntegrationTests.Security;

// UseForwardedHeaders with the options of CampusMarketSetup: X-Forwarded-For / X-Forwarded-Proto are used only when
// the connection comes from loopback or a ForwardedHeaders:KnownNetworks range, and only their last entry (ForwardLimit 1).
// The connection address is set with X-Test-Remote-Ip (TestRemoteIpStartupFilter); ForwardedRequestProbe records
// the IP and scheme the app ended up with.
public sealed class ForwardedHeadersTests : IntegrationTestBase
{
    private const string Url = "/api/v1/categories";
    private const string ForwardedFor = "X-Forwarded-For";
    private const string ForwardedProto = "X-Forwarded-Proto";
    private const string ClientIp = "203.0.113.7";
    private const string Password = "secret12";
    private const string OtherEmail = "bogdan@student.ro";
    private const int SeededCategories = 5;

    private static readonly DateTimeOffset CreatedAt = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);

    private readonly ForwardedRequestProbe _probe = new();

    [Fact]
    public async Task Given_LoopbackProxy_When_Forwarding_Then_ClientIpAndSchemeComeFromTheHeaders()
    {
        // Arrange
        await using var api = Api();
        using var client = api.CreateClient();
        using var request = Request("127.0.0.1", ClientIp, "https");

        // Act
        var response = await client.SendAsync(request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        _probe.Requests.Should().ContainSingle().Which.Should().Be(new ForwardedRequest(ClientIp, "https"));
        await AssertCategoriesUnchangedAsync();
    }

    [Fact]
    public async Task Given_ProxyInConfiguredKnownNetwork_When_Forwarding_Then_ClientIpAndSchemeComeFromTheHeaders()
    {
        // Arrange
        await using var api = Api("10.0.0.0/8");
        using var client = api.CreateClient();
        using var request = Request("10.1.2.3", ClientIp, "https");

        // Act
        var response = await client.SendAsync(request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        _probe.Requests.Should().ContainSingle().Which.Should().Be(new ForwardedRequest(ClientIp, "https"));
        await AssertCategoriesUnchangedAsync();
    }

    [Theory]
    [InlineData(null, "198.51.100.20")]
    [InlineData("10.0.0.0/8", "192.168.1.5")]
    public async Task Given_UntrustedConnection_When_SendingForwardedHeaders_Then_TheyAreIgnored(string? knownNetwork, string connectionIp)
    {
        // Arrange
        await using var api = Api(knownNetwork);
        using var client = api.CreateClient();
        using var request = Request(connectionIp, ClientIp, "https");

        // Act
        var response = await client.SendAsync(request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        _probe.Requests.Should().ContainSingle().Which.Should().Be(new ForwardedRequest(connectionIp, "http"));
        await AssertCategoriesUnchangedAsync();
    }

    [Fact]
    public async Task Given_SpoofedFirstEntry_When_Forwarding_Then_OnlyTheLastEntryIsUsed()
    {
        // Arrange: the client sent its own X-Forwarded-For "6.6.6.6"; the proxy appended the address it saw.
        await using var api = Api();
        using var client = api.CreateClient();
        using var request = Request("127.0.0.1", $"6.6.6.6, {ClientIp}", "https");

        // Act
        var response = await client.SendAsync(request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        _probe.Requests.Should().ContainSingle().Which.RemoteIp.Should().Be(ClientIp);
        await AssertCategoriesUnchangedAsync();
    }

    [Fact]
    public async Task Given_ClientsBehindTheSameProxy_When_OneExhaustsTheLoginLimit_Then_AnotherClientStillLogsIn()
    {
        // Arrange: the first client's five wrong passwords are for another account, so the per-account lockout
        // (5 failures) locks that account and never the one the second client logs in with.
        var member = Member.Register("Ana Popescu", "ana@student.ro", new AspNetPasswordHasher().Hash(Password), CreatedAt).Value;
        var other = Member.Register("Bogdan Ionescu", OtherEmail, new AspNetPasswordHasher().Hash(Password), CreatedAt).Value;
        await SeedAsync(member, other);
        await using var api = Api();
        using var client = api.CreateClient();
        await ExhaustLoginLimitAsync(client, "203.0.113.1", OtherEmail);
        using var request = LoginRequest("203.0.113.2", Password);

        // Act
        var response = await client.SendAsync(request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var members = await QueryDbAsync(db => db.Set<Member>().CountAsync());
        members.Should().Be(2);
    }

    [Fact]
    public async Task Given_ClientBehindTheProxy_When_ExceedingTheLoginLimit_Then_Returns429()
    {
        // Arrange
        var member = Member.Register("Ana Popescu", "ana@student.ro", new AspNetPasswordHasher().Hash(Password), CreatedAt).Value;
        await SeedAsync(member);
        await using var api = Api();
        using var client = api.CreateClient();
        await ExhaustLoginLimitAsync(client, "203.0.113.1");
        using var request = LoginRequest("203.0.113.1", Password);

        // Act
        var response = await client.SendAsync(request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("Request.TooManyRequests");
        var members = await QueryDbAsync(db => db.Set<Member>().CountAsync());
        members.Should().Be(1);
    }

    [Fact]
    public async Task Given_MalformedKnownNetwork_When_StartingTheApp_Then_StartupFails()
    {
        // Arrange
        await using var api = Api("not-a-network");

        // Act
        var act = () => api.CreateClient();

        // Assert
        act.Should().Throw<FormatException>();
        await AssertCategoriesUnchangedAsync();
    }

    // A copy of the API that takes the connection address from X-Test-Remote-Ip and records what the app saw.
    private WebApplicationFactory<Program> Api(string? knownNetwork = null) =>
        Factory.WithWebHostBuilder(builder =>
        {
            if (knownNetwork is not null)
                builder.UseSetting("ForwardedHeaders:KnownNetworks:0", knownNetwork);
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<IStartupFilter>(_probe);
                services.AddSingleton<IStartupFilter, TestRemoteIpStartupFilter>();
            });
        });

    private static HttpRequestMessage Request(string connectionIp, string forwardedFor, string forwardedProto)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, Url);
        request.Headers.Add(TestRemoteIpStartupFilter.HeaderName, connectionIp);
        request.Headers.Add(ForwardedFor, forwardedFor);
        request.Headers.Add(ForwardedProto, forwardedProto);
        return request;
    }

    // A login through the loopback proxy for the client address given in X-Forwarded-For.
    private static HttpRequestMessage LoginRequest(string clientIp, string password, string email = "ana@student.ro")
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/login")
        {
            Content = JsonContent.Create(new LoginRequest(email, password), options: Json)
        };
        request.Headers.Add(TestRemoteIpStartupFilter.HeaderName, "127.0.0.1");
        request.Headers.Add(ForwardedFor, clientIp);
        return request;
    }

    // Five wrong-password logins from this client address: the limit of the "login" policy.
    private static async Task ExhaustLoginLimitAsync(HttpClient client, string clientIp, string email = "ana@student.ro")
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            using var request = LoginRequest(clientIp, "wrong-password", email);
            var response = await client.SendAsync(request);
            response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }
    }

    private async Task AssertCategoriesUnchangedAsync()
    {
        var categories = await QueryDbAsync(db => db.Set<ListingCategory>().CountAsync());
        categories.Should().Be(SeededCategories);
    }
}
