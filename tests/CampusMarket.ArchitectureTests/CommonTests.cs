using NetArchTest.Rules;

namespace CampusMarket.ArchitectureTests;

// Common holds the CQRS contracts, the ports (interfaces such as ITranslator, IPhotoStorage,
// IStripeWebhookVerifier) and their options. Infrastructure implements the ports and Features use them,
// so Common must stay free of both and of the concrete frameworks behind the ports.
public class CommonTests : ArchitectureTestBase
{
    private const string CommonNamespace = "CampusMarket.Api.Common";

    // The only Common type that uses ASP.NET Core: FormFiles reads an IFormFile for the upload endpoints.
    private const string CommonHttpNamespace = "CampusMarket.Api.Common.Http";

    [Fact]
    public void Given_CommonTypes_When_CheckingDependencies_Then_DoNotDependOnFeatures()
    {
        var commonTypes = Types.InAssembly(ApiAssembly)
            .That().ResideInNamespace(CommonNamespace);

        commonTypes.GetTypes().Should().NotBeEmpty(
            "the Common namespace must contain at least one type for this rule to be meaningful");

        var result = commonTypes
            .Should().NotHaveDependencyOn("CampusMarket.Api.Features")
            .GetResult();

        result.IsSuccessful.Should().BeTrue(
            "these Common types depend on Features: {0}",
            string.Join(", ", result.FailingTypeNames ?? []));
    }

    [Fact]
    public void Given_CommonTypes_When_CheckingDependencies_Then_DoNotDependOnInfrastructure()
    {
        var commonTypes = Types.InAssembly(ApiAssembly)
            .That().ResideInNamespace(CommonNamespace);

        commonTypes.GetTypes().Should().NotBeEmpty(
            "the Common namespace must contain at least one type for this rule to be meaningful");

        var result = commonTypes
            .Should().NotHaveDependencyOn("CampusMarket.Api.Infrastructure")
            .GetResult();

        result.IsSuccessful.Should().BeTrue(
            "these Common types depend on Infrastructure: {0}",
            string.Join(", ", result.FailingTypeNames ?? []));
    }

    [Fact]
    public void Given_CommonTypes_When_CheckingDependencies_Then_DoNotDependOnEntityFrameworkCore()
    {
        var commonTypes = Types.InAssembly(ApiAssembly)
            .That().ResideInNamespace(CommonNamespace);

        commonTypes.GetTypes().Should().NotBeEmpty(
            "the Common namespace must contain at least one type for this rule to be meaningful");

        var result = commonTypes
            .Should().NotHaveDependencyOnAny(
                "Microsoft.EntityFrameworkCore",
                "Npgsql",
                "Pgvector")
            .GetResult();

        result.IsSuccessful.Should().BeTrue(
            "these Common types depend on EF Core or the PostgreSQL provider: {0}",
            string.Join(", ", result.FailingTypeNames ?? []));
    }

    [Fact]
    public void Given_CommonTypes_When_CheckingDependencies_Then_DoNotDependOnMicrosoftML()
    {
        var commonTypes = Types.InAssembly(ApiAssembly)
            .That().ResideInNamespace(CommonNamespace);

        commonTypes.GetTypes().Should().NotBeEmpty(
            "the Common namespace must contain at least one type for this rule to be meaningful");

        // Covers Microsoft.ML, Microsoft.ML.OnnxRuntime and Microsoft.ML.Tokenizers.
        var result = commonTypes
            .Should().NotHaveDependencyOn("Microsoft.ML")
            .GetResult();

        result.IsSuccessful.Should().BeTrue(
            "these Common types depend on Microsoft.ML: {0}",
            string.Join(", ", result.FailingTypeNames ?? []));
    }

    [Fact]
    public void Given_CommonTypes_When_CheckingDependencies_Then_DoNotDependOnExternalServiceSdks()
    {
        var commonTypes = Types.InAssembly(ApiAssembly)
            .That().ResideInNamespace(CommonNamespace);

        commonTypes.GetTypes().Should().NotBeEmpty(
            "the Common namespace must contain at least one type for this rule to be meaningful");

        // The ports in Common hide these SDKs; only their Infrastructure implementations may use them.
        // Stripe is listed by its types: NetArchTest 1.3.2 reports the bare prefix "Stripe" for our own
        // CampusMarket.Api.Common.Payments.StripeOptions (a plain POCO), and "Stripe." matches nothing at all.
        var result = commonTypes
            .Should().NotHaveDependencyOnAny(
                "Stripe.Checkout",
                "Stripe.StripeClient",
                "Stripe.Event",
                "Stripe.EventUtility",
                "Stripe.StripeException",
                "Amazon",
                "SkiaSharp",
                "Lib.Net.Http.WebPush")
            .GetResult();

        result.IsSuccessful.Should().BeTrue(
            "these Common types depend on an external service SDK: {0}",
            string.Join(", ", result.FailingTypeNames ?? []));
    }

    [Fact]
    public void Given_CommonTypesOutsideHttp_When_CheckingDependencies_Then_DoNotDependOnAspNetCore()
    {
        var commonTypes = Types.InAssembly(ApiAssembly)
            .That().ResideInNamespace(CommonNamespace)
            .And().DoNotResideInNamespace(CommonHttpNamespace);

        commonTypes.GetTypes().Should().NotBeEmpty(
            "the Common namespace outside Common.Http must contain at least one type for this rule to be meaningful");

        var result = commonTypes
            .Should().NotHaveDependencyOn("Microsoft.AspNetCore")
            .GetResult();

        result.IsSuccessful.Should().BeTrue(
            "these Common types (outside Common.Http) depend on Microsoft.AspNetCore: {0}",
            string.Join(", ", result.FailingTypeNames ?? []));
    }
}
