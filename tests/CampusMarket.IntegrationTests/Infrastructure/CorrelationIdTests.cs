using System.Net;
using System.Net.Http.Json;
using CampusMarket.Api.Infrastructure.Logging;
using FluentAssertions;

namespace CampusMarket.IntegrationTests.Infrastructure;

public sealed class CorrelationIdTests : IntegrationTestBase
{
    [Fact]
    public async Task Given_NoCorrelationIdHeader_When_GettingListings_Then_ResponseHasNewGuidId()
    {
        // Arrange
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/listings");

        // Act
        var response = await Client.SendAsync(request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.TryGetValues(CorrelationIdMiddleware.HeaderName, out var values).Should().BeTrue();
        var id = values!.Single();
        id.Should().NotBeEmpty();
        Guid.TryParse(id, out _).Should().BeTrue();
    }

    [Fact]
    public async Task Given_CorrelationIdHeader_When_GettingListings_Then_ResponseHasTheSameId()
    {
        // Arrange
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/listings");
        request.Headers.Add(CorrelationIdMiddleware.HeaderName, "test-123");

        // Act
        var response = await Client.SendAsync(request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.GetValues(CorrelationIdMiddleware.HeaderName).Should().Equal("test-123");
    }

    [Fact]
    public async Task Given_UnknownListing_When_GettingListingById_Then_Returns404WithCorrelationId()
    {
        // Arrange
        var request = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/listings/{Guid.NewGuid()}");

        // Act
        var response = await Client.SendAsync(request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        response.Headers.TryGetValues(CorrelationIdMiddleware.HeaderName, out var values).Should().BeTrue();
        values!.Single().Should().NotBeEmpty();
    }

    [Theory]
    [InlineData("Abc_123-xyz")]
    [InlineData("0123456789012345678901234567890123456789012345678901234567890123")] // 64 characters
    public async Task Given_ValidHeader_When_GettingListings_Then_ItIsEchoed(string id)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/listings");
        request.Headers.Add(CorrelationIdMiddleware.HeaderName, id);

        var response = await Client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.GetValues(CorrelationIdMiddleware.HeaderName).Should().Equal(id);
    }

    [Theory]
    [InlineData("has space")]
    [InlineData("semi;colon")]
    [InlineData("<script>")]
    [InlineData("01234567890123456789012345678901234567890123456789012345678901234")] // 65 characters
    public async Task Given_InvalidHeader_When_GettingListings_Then_ItIsReplacedByAGuid(string id)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/listings");
        request.Headers.TryAddWithoutValidation(CorrelationIdMiddleware.HeaderName, id);

        var response = await Client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var returned = response.Headers.GetValues(CorrelationIdMiddleware.HeaderName).Single();
        returned.Should().NotBe(id);
        Guid.TryParse(returned, out _).Should().BeTrue();
    }

    [Fact]
    public async Task Given_ValidHeader_When_ErrorResponse_Then_TraceIdEqualsTheCorrelationId()
    {
        var request = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/listings/{Guid.NewGuid()}");
        request.Headers.Add(CorrelationIdMiddleware.HeaderName, "trace-me_42");

        var response = await Client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        response.Headers.GetValues(CorrelationIdMiddleware.HeaderName).Should().Equal("trace-me_42");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.TraceId.Should().Be("trace-me_42");
    }

    [Fact]
    public async Task Given_NoHeader_When_UnknownRoute_Then_TraceIdEqualsTheGeneratedHeader()
    {
        var response = await Client.GetAsync("/api/v1/does-not-exist");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        var id = response.Headers.GetValues(CorrelationIdMiddleware.HeaderName).Single();
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.TraceId.Should().Be(id);
    }
}
