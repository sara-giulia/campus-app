using CampusMarket.Api.Common.Push;
using CampusMarket.Api.Domain.Push;

namespace CampusMarket.UnitTests.Domain.Push;

public class PushSubscriptionTests
{
    private const string Endpoint = "https://push.example.com/send/abc";
    private static readonly Guid MemberId = Guid.NewGuid();
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Given_ValidValues_When_Creating_Then_KeepsThem()
    {
        var result = PushSubscription.Create(MemberId, Endpoint, "Ab1-_=", "xyz", Now);

        result.Value.Id.Should().NotBeEmpty();
        result.Value.Should().BeEquivalentTo(
            new { MemberId, Endpoint, P256dh = "Ab1-_=", Auth = "xyz", CreatedAt = Now });
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not a url")]
    [InlineData("http://push.example.com/a")]
    [InlineData("https://localhost/a")]
    [InlineData("https://db./a")]
    [InlineData("https://127.0.0.1/a")]
    [InlineData("https://[::1]/a")]
    public void Given_BadEndpoint_When_Creating_Then_ReturnsInvalidEndpoint(string? endpoint)
    {
        var result = PushSubscription.Create(MemberId, endpoint, "key", "auth", Now);

        result.Error.Code.Should().Be("Push.InvalidEndpoint");
    }

    [Fact]
    public void Given_TooLongEndpoint_When_Creating_Then_ReturnsInvalidEndpoint()
    {
        var endpoint = Endpoint + new string('a', PushSubscription.MaxEndpointLength);

        PushSubscription.Create(MemberId, endpoint, "key", "auth", Now).Error.Code.Should().Be("Push.InvalidEndpoint");
    }

    [Theory]
    [InlineData(null, "auth")]
    [InlineData("", "auth")]
    [InlineData("has space", "auth")]
    [InlineData("key", null)]
    [InlineData("key", "a+b")]
    public void Given_BadKeys_When_Creating_Then_ReturnsInvalidKeys(string? p256dh, string? auth)
    {
        PushSubscription.Create(MemberId, Endpoint, p256dh, auth, Now).Error.Code.Should().Be("Push.InvalidKeys");
    }

    [Fact]
    public void Given_TooLongKey_When_Creating_Then_ReturnsInvalidKeys()
    {
        var key = new string('a', PushSubscription.MaxKeyLength + 1);

        PushSubscription.Create(MemberId, Endpoint, key, "auth", Now).Error.Code.Should().Be("Push.InvalidKeys");
    }

    [Theory]
    [InlineData("public", "private", "mailto:a@example.com", true)]
    [InlineData("", "private", "mailto:a@example.com", false)]
    [InlineData("public", " ", "mailto:a@example.com", false)]
    [InlineData("public", "private", "", false)]
    public void Given_PushOptions_When_CheckingConfiguration_Then_NeedsAllThreeValues(
        string publicKey, string privateKey, string subject, bool configured)
    {
        var options = new PushOptions { VapidPublicKey = publicKey, VapidPrivateKey = privateKey, VapidSubject = subject };

        options.IsConfigured.Should().Be(configured);
    }
}
