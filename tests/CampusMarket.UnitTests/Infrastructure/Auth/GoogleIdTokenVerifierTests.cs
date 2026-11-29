using System.Net;
using System.Net.Http.Json;
using CampusMarket.Api.Infrastructure.Auth;
using CampusMarket.UnitTests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace CampusMarket.UnitTests.Infrastructure.Auth;

public class GoogleIdTokenVerifierTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private const string ClientId = "client-id.apps.googleusercontent.com";
    private const string FutureExp = "1900000000";
    private const string PastExp = "1600000000";

    private static GoogleIdTokenVerifier BuildVerifier(
        StubHandler handler, string clientId = ClientId, DateTimeOffset? now = null)
    {
        var httpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://oauth2.googleapis.com/")
        };
        var options = Options.Create(new GoogleOptions { ClientId = clientId });
        return new GoogleIdTokenVerifier(
            httpClient,
            options,
            new FixedTimeProvider(now ?? Now),
            NullLogger<GoogleIdTokenVerifier>.Instance);
    }

    private static GoogleIdTokenVerifier.TokenInfoResponse ValidBody(
        string aud = ClientId,
        string iss = "https://accounts.google.com",
        string sub = "google-sub-123",
        string email = "ada@ubb.ro",
        string emailVerified = "true",
        string? name = "Ada",
        string exp = FutureExp) => new(aud, iss, sub, email, emailVerified, name, exp);

    [Fact]
    public async Task Given_ValidResponse_When_Verifying_Then_ReturnsPayload()
    {
        var verifier = BuildVerifier(StubHandler.Returning(ValidBody()));

        var result = await verifier.VerifyAsync("id-token", CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Subject.Should().Be("google-sub-123");
        result.Value.Email.Should().Be("ada@ubb.ro");
        result.Value.Name.Should().Be("Ada");
    }

    [Fact]
    public async Task Given_NameMissing_When_Verifying_Then_ReturnsEmptyName()
    {
        var verifier = BuildVerifier(StubHandler.Returning(ValidBody(name: null)));

        var result = await verifier.VerifyAsync("id-token", CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Name.Should().Be(string.Empty);
    }

    [Fact]
    public async Task Given_IssuerWithoutScheme_When_Verifying_Then_ReturnsPayload()
    {
        var verifier = BuildVerifier(StubHandler.Returning(ValidBody(iss: "accounts.google.com")));

        var result = await verifier.VerifyAsync("id-token", CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Given_EmptyToken_When_Verifying_Then_ReturnsInvalidToken(string token)
    {
        var verifier = BuildVerifier(StubHandler.Throwing(new InvalidOperationException("should not call")));

        var result = await verifier.VerifyAsync(token, CancellationToken.None);

        AssertInvalid(result);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Given_ClientIdNotConfigured_When_Verifying_Then_ReturnsInvalidToken(string clientId)
    {
        var verifier = BuildVerifier(
            StubHandler.Throwing(new InvalidOperationException("should not call")), clientId);

        var result = await verifier.VerifyAsync("id-token", CancellationToken.None);

        AssertInvalid(result);
    }

    [Fact]
    public async Task Given_HttpError_When_Verifying_Then_ReturnsInvalidToken()
    {
        var verifier = BuildVerifier(StubHandler.ReturningStatus(HttpStatusCode.BadRequest));

        var result = await verifier.VerifyAsync("id-token", CancellationToken.None);

        AssertInvalid(result);
    }

    [Fact]
    public async Task Given_HttpRequestException_When_Verifying_Then_ReturnsInvalidToken()
    {
        var verifier = BuildVerifier(StubHandler.Throwing(new HttpRequestException("network")));

        var result = await verifier.VerifyAsync("id-token", CancellationToken.None);

        AssertInvalid(result);
    }

    [Fact]
    public async Task Given_NullJsonBody_When_Verifying_Then_ReturnsInvalidToken()
    {
        var verifier = BuildVerifier(StubHandler.ReturningRawBody("null"));

        var result = await verifier.VerifyAsync("id-token", CancellationToken.None);

        AssertInvalid(result);
    }

    [Fact]
    public async Task Given_AudienceMismatch_When_Verifying_Then_ReturnsInvalidToken()
    {
        var verifier = BuildVerifier(StubHandler.Returning(ValidBody(aud: "other-client.apps.googleusercontent.com")));

        var result = await verifier.VerifyAsync("id-token", CancellationToken.None);

        AssertInvalid(result);
    }

    [Fact]
    public async Task Given_IssuerMismatch_When_Verifying_Then_ReturnsInvalidToken()
    {
        var verifier = BuildVerifier(StubHandler.Returning(ValidBody(iss: "evil.example.com")));

        var result = await verifier.VerifyAsync("id-token", CancellationToken.None);

        AssertInvalid(result);
    }

    [Theory]
    [InlineData("false")]
    [InlineData("")]
    [InlineData("TRUE")]
    public async Task Given_EmailVerifiedFlag_When_Verifying_Then_FollowsExpected(string value)
    {
        var verifier = BuildVerifier(StubHandler.Returning(ValidBody(emailVerified: value)));

        var result = await verifier.VerifyAsync("id-token", CancellationToken.None);

        if (string.Equals(value, "TRUE", StringComparison.OrdinalIgnoreCase))
            result.IsSuccess.Should().BeTrue();
        else
            AssertInvalid(result);
    }

    [Fact]
    public async Task Given_MissingEmail_When_Verifying_Then_ReturnsInvalidToken()
    {
        var verifier = BuildVerifier(StubHandler.Returning(ValidBody(email: "")));

        var result = await verifier.VerifyAsync("id-token", CancellationToken.None);

        AssertInvalid(result);
    }

    [Fact]
    public async Task Given_MissingSubject_When_Verifying_Then_ReturnsInvalidToken()
    {
        var verifier = BuildVerifier(StubHandler.Returning(ValidBody(sub: "")));

        var result = await verifier.VerifyAsync("id-token", CancellationToken.None);

        AssertInvalid(result);
    }

    [Fact]
    public async Task Given_ExpNotANumber_When_Verifying_Then_ReturnsInvalidToken()
    {
        var verifier = BuildVerifier(StubHandler.Returning(ValidBody(exp: "soon")));

        var result = await verifier.VerifyAsync("id-token", CancellationToken.None);

        AssertInvalid(result);
    }

    [Fact]
    public async Task Given_ExpInThePast_When_Verifying_Then_ReturnsInvalidToken()
    {
        var verifier = BuildVerifier(StubHandler.Returning(ValidBody(exp: PastExp)));

        var result = await verifier.VerifyAsync("id-token", CancellationToken.None);

        AssertInvalid(result);
    }

    [Fact]
    public async Task Given_ExpExactlyAtNow_When_Verifying_Then_ReturnsInvalidToken()
    {
        var now = DateTimeOffset.FromUnixTimeSeconds(long.Parse(FutureExp, System.Globalization.CultureInfo.InvariantCulture));
        var verifier = BuildVerifier(StubHandler.Returning(ValidBody()), now: now);

        var result = await verifier.VerifyAsync("id-token", CancellationToken.None);

        AssertInvalid(result);
    }

    [Fact]
    public async Task Given_ValidResponse_When_Verifying_Then_SendsIdTokenAsEscapedQueryParameter()
    {
        var handler = StubHandler.Returning(ValidBody());
        var verifier = BuildVerifier(handler);

        await verifier.VerifyAsync("abc=def", CancellationToken.None);

        handler.LastRequestUri.Should().NotBeNull();
        handler.LastRequestUri!.PathAndQuery.Should().Contain("tokeninfo?id_token=abc%3Ddef");
    }

    private static void AssertInvalid<T>(CampusMarket.Api.Domain.Common.Result<T> result)
    {
        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Auth.InvalidGoogleToken");
        result.Error.Message.Should().Be("The Google sign-in token is not valid.");
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _factory;

        public Uri? LastRequestUri { get; private set; }

        private StubHandler(Func<HttpRequestMessage, HttpResponseMessage> factory)
        {
            _factory = factory;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastRequestUri = request.RequestUri;
            return Task.FromResult(_factory(request));
        }

        public static StubHandler Returning(GoogleIdTokenVerifier.TokenInfoResponse body) =>
            new(_ => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(body)
            });

        public static StubHandler ReturningRawBody(string body) =>
            new(_ => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json")
            });

        public static StubHandler ReturningStatus(HttpStatusCode status) =>
            new(_ => new HttpResponseMessage(status));

        public static StubHandler Throwing(Exception exception) =>
            new(_ => throw exception);
    }
}
