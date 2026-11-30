using CampusMarket.Api.Common.Images;

namespace CampusMarket.UnitTests.Common.Images;

public class ImageGenerationOptionsTests
{
    [Fact]
    public void Given_ProviderNames_When_Reading_Then_CloudflareIsCloudflare()
    {
        var provider = ImageGenerationOptions.CloudflareProvider;

        provider.Should().Be("Cloudflare");
    }

    [Fact]
    public void Given_NewOptions_When_Reading_Then_DailyLimitIsOneHundred()
    {
        var options = new ImageGenerationOptions();

        options.DailyLimit.Should().Be(100);
    }

    [Fact]
    public void Given_NewOptions_When_Reading_Then_CloudflareHasItsDefaults()
    {
        var options = new ImageGenerationOptions();

        options.Cloudflare.BaseUrl.Should().Be("https://api.cloudflare.com/client/v4/");
        options.Cloudflare.ImageModel.Should().Be("@cf/black-forest-labs/flux-1-schnell");
        options.Cloudflare.Steps.Should().Be(4);
        options.Cloudflare.UseTextModel.Should().BeTrue();
        options.Cloudflare.TextModel.Should().Be("@cf/meta/llama-3.1-8b-instruct");
        options.Cloudflare.TimeoutSeconds.Should().Be(60);
        options.Cloudflare.TextTimeoutSeconds.Should().Be(15);
        options.Cloudflare.AccountId.Should().BeNull();
        options.Cloudflare.ApiToken.Should().BeNull();
    }

    [Fact]
    public void Given_AccountIdAndToken_When_CheckingCredentials_Then_ReturnsTrue()
    {
        var options = new CloudflareImageOptions { AccountId = "account", ApiToken = "token" };

        var hasCredentials = options.HasCredentials;

        hasCredentials.Should().BeTrue();
    }

    [Theory]
    [InlineData(null, "token")]
    [InlineData("", "token")]
    [InlineData("   ", "token")]
    [InlineData("account", null)]
    [InlineData("account", "")]
    [InlineData("account", "   ")]
    [InlineData(null, null)]
    public void Given_MissingAccountIdOrToken_When_CheckingCredentials_Then_ReturnsFalse(string? accountId, string? apiToken)
    {
        var options = new CloudflareImageOptions { AccountId = accountId, ApiToken = apiToken };

        var hasCredentials = options.HasCredentials;

        hasCredentials.Should().BeFalse();
    }
}
