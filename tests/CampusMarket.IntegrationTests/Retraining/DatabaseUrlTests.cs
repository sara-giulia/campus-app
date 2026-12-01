extern alias retrainer;

using FluentAssertions;
using retrainer::CampusMarket.ML.Retrainer;
using Npgsql;

namespace CampusMarket.IntegrationTests.Retraining;

// DatabaseUrl of the retrainer: the NEON_DATABASE_URL secret is a postgresql:// URL, Npgsql wants key/value pairs.
// A pure function: no API and no database here (like SmtpEmailSenderTests).
public sealed class DatabaseUrlTests
{
    private static NpgsqlConnectionStringBuilder Parse(string? connectionString) => new(connectionString);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Given_NoValue_When_Converting_Then_ReturnsNull(string? value)
    {
        // Act
        var result = DatabaseUrl.ToConnectionString(value);

        // Assert
        result.Should().BeNull();
    }

    [Fact]
    public void Given_AKeyValueConnectionString_When_Converting_Then_ItIsReturnedTrimmed()
    {
        // Act
        var result = DatabaseUrl.ToConnectionString("  Host=localhost;Database=campusmarket  ");

        // Assert
        result.Should().Be("Host=localhost;Database=campusmarket");
    }

    [Fact]
    public void Given_ANeonUrl_When_Converting_Then_EveryPartIsKeptAndDecoded()
    {
        // Act
        var result = DatabaseUrl.ToConnectionString(
            " postgresql://campus%20user:p%40ss%3Aword@ep-test.eu-central-1.aws.neon.tech:6543/campus%20db?sslmode=require&channel_binding=require ");

        // Assert
        var builder = Parse(result);
        builder.Host.Should().Be("ep-test.eu-central-1.aws.neon.tech");
        builder.Port.Should().Be(6543);
        builder.Database.Should().Be("campus db");
        builder.Username.Should().Be("campus user");
        builder.Password.Should().Be("p@ss:word");
        builder.SslMode.Should().Be(SslMode.Require);
        builder.ChannelBinding.Should().Be(ChannelBinding.Require);
    }

    [Fact]
    public void Given_APostgresUrlWithoutPortPasswordOrQuery_When_Converting_Then_TheDefaultsAreUsed()
    {
        // Act
        var result = DatabaseUrl.ToConnectionString("POSTGRES://campus@db.example/campusmarket");

        // Assert
        var builder = Parse(result);
        builder.Host.Should().Be("db.example");
        builder.Port.Should().Be(5432);
        builder.Database.Should().Be("campusmarket");
        builder.Username.Should().Be("campus");
        builder.Password.Should().BeNull();
        builder.SslMode.Should().Be(SslMode.Require);
    }

    [Theory]
    [InlineData("sslmode=verify-full", SslMode.VerifyFull, ChannelBinding.Prefer)]
    [InlineData("sslmode=disable", SslMode.Disable, ChannelBinding.Prefer)]
    [InlineData("sslmode=sometimes", SslMode.Require, ChannelBinding.Prefer)]
    [InlineData("channel_binding=disable", SslMode.Require, ChannelBinding.Disable)]
    [InlineData("channel_binding=always", SslMode.Require, ChannelBinding.Prefer)]
    [InlineData("application_name=campus&&flag&SSLMODE=allow", SslMode.Allow, ChannelBinding.Prefer)]
    public void Given_QuerySettings_When_Converting_Then_OnlyValidSslModeAndChannelBindingAreUsed(
        string query, SslMode sslMode, ChannelBinding channelBinding)
    {
        // Act
        var result = DatabaseUrl.ToConnectionString($"postgresql://campus:secret@db.example:5433/campusmarket?{query}");

        // Assert
        var builder = Parse(result);
        builder.SslMode.Should().Be(sslMode);
        builder.ChannelBinding.Should().Be(channelBinding);
        builder.ApplicationName.Should().BeNull();
        builder.Port.Should().Be(5433);
    }
}
