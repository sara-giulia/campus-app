using System.Net;
using System.Text.Json.Nodes;
using CampusMarket.Api.Domain.Listings;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace CampusMarket.IntegrationTests.Infrastructure;

// The test host runs in Development, so the OpenAPI document is mapped at /openapi/v1.json.
public sealed class OpenApiTests : IntegrationTestBase
{
    private const string ListingsPath = "/api/v1/listings";

    // The query parameters of GET /api/v1/listings exactly as the OpenAPI document publishes them today
    // (smells report, PR B3): camelCase names, none required, and these schemas. A refactor of the
    // endpoint's parameters (for example to an [AsParameters] record) must keep this contract.
    private const string DecimalSchema =
        """{ "pattern": "^-?(?:0|[1-9]\\d*)(?:\\.\\d+)?$", "type": ["number", "string"], "format": "double" }""";
    private const string IntSchema =
        """{ "pattern": "^-?(?:0|[1-9]\\d*)$", "type": ["integer", "string"], "format": "int32" }""";
    private const string StringSchema = """{ "type": "string" }""";

    // The Theory below (Given_OpenApiDocument_When_ReadingAGetListingsParameter_Then_ItsSchemaIsTheOnePublishedToday)
    // pins the exact schema for primitives whose OpenAPI shape depends on query-string binding. `verifiedSellerOnly`
    // (bool?) is checked separately in Given_OpenApiDocument_When_ReadingVerifiedSellerOnlyParameter_Then_IsBoolean
    // so a .NET minor update that tweaks the bool schema shape only changes one test.
    public static readonly TheoryData<string, string> ListingsQueryParameters = new()
    {
        { "category", """{ "$ref": "#/components/schemas/Category" }""" },
        { "minPrice", DecimalSchema },
        { "maxPrice", DecimalSchema },
        { "search", StringSchema },
        { "condition", """{ "$ref": "#/components/schemas/Condition" }""" },
        { "sort", StringSchema },
        { "page", IntSchema },
        { "pageSize", IntSchema },
        { "lang", StringSchema },
        { "pickupPointId", """{ "type": "string", "format": "uuid" }""" }
    };

    private static readonly string[] ListingsQueryParameterNames =
        ["category", "minPrice", "maxPrice", "search", "condition", "sort", "page", "pageSize", "lang", "pickupPointId", "verifiedSellerOnly"];

    [Fact]
    public async Task Given_DevelopmentEnvironment_When_GettingOpenApiDocument_Then_Returns200WithApiPaths()
    {
        // Act
        var response = await Client.GetAsync("/openapi/v1.json");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/json");

        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("/api/v1/listings");
        body.Should().Contain("/api/v1/auth/login");

        var count = await QueryDbAsync(db => db.Set<Listing>().CountAsync());
        count.Should().Be(0);
    }

    [Fact]
    public async Task Given_OpenApiDocument_When_ReadingGetListingsParameters_Then_PublishesExactlyTheElevenCamelCaseQueryParametersNoneRequired()
    {
        // Act
        var response = await Client.GetAsync("/openapi/v1.json");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var parameters = await ListingsGetParametersAsync(response);

        parameters.Select(p => p["name"]!.GetValue<string>()).Should().BeEquivalentTo(ListingsQueryParameterNames);
        parameters.Should().OnlyContain(p => p["in"]!.GetValue<string>() == "query");
        parameters.Should().OnlyContain(p => p["required"] == null || !p["required"]!.GetValue<bool>(),
            "every query parameter of the search is optional today");

        var count = await QueryDbAsync(db => db.Set<Listing>().CountAsync());
        count.Should().Be(0);
    }

    [Theory]
    [MemberData(nameof(ListingsQueryParameters))]
    public async Task Given_OpenApiDocument_When_ReadingAGetListingsParameter_Then_ItsSchemaIsTheOnePublishedToday(string name, string expectedSchema)
    {
        // Act
        var response = await Client.GetAsync("/openapi/v1.json");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var parameters = await ListingsGetParametersAsync(response);

        var parameter = parameters.Should().ContainSingle(p => p["name"]!.GetValue<string>() == name).Subject;
        var schema = parameter["schema"]!;
        JsonNode.DeepEquals(schema, JsonNode.Parse(expectedSchema)).Should().BeTrue(
            $"the schema of '{name}' must stay {expectedSchema}, but it is {schema.ToJsonString()}");

        var count = await QueryDbAsync(db => db.Set<Listing>().CountAsync());
        count.Should().Be(0);
    }

    [Fact]
    public async Task Given_OpenApiDocument_When_ReadingVerifiedSellerOnlyParameter_Then_IsBoolean()
    {
        // Act
        var response = await Client.GetAsync("/openapi/v1.json");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var parameters = await ListingsGetParametersAsync(response);

        var parameter = parameters.Should().ContainSingle(p => p["name"]!.GetValue<string>() == "verifiedSellerOnly").Subject;
        var schema = parameter["schema"]!.ToJsonString();
        // The exact bool?-from-query shape depends on the ASP.NET Core OpenAPI generator version (plain
        // { "type": "boolean" } on some, { "type": ["boolean", "string"] } with a pattern on others); the
        // test keeps the loose invariant that "boolean" appears in the type while still proving the
        // parameter is published.
        schema.Should().Contain("boolean");

        var count = await QueryDbAsync(db => db.Set<Listing>().CountAsync());
        count.Should().Be(0);
    }

    private static async Task<List<JsonNode>> ListingsGetParametersAsync(HttpResponseMessage response)
    {
        var document = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
        var parameters = document["paths"]![ListingsPath]!["get"]!["parameters"]!.AsArray();
        return parameters.Select(p => p!).ToList();
    }
}
