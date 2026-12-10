using System.Reflection;
using CampusMarket.Api.Common.Validation;
using NetArchTest.Rules;

namespace CampusMarket.ArchitectureTests;

// IValidatable is the shape check of a request (required fields, lengths, ranges) run by ValidationFilter
// before the endpoint. Requests belong to their slice, so every implementation lives in Features and is sealed.
//
// When this file was written no type implemented IValidatable yet, so the selection on the API assembly is
// empty and the usual "selection is not empty" check would fail. NetArchTest reports an empty selection as
// a success, so the API tests alone could also pass for a selection that never matches anything. The two
// canary tests run the same rules on this test assembly, where UnsealedValidatableOutsideFeatures breaks
// both: they prove that ImplementInterface finds IValidatable implementations and that the rules catch them.
public class ValidationTests : ArchitectureTestBase
{
    private const string FeaturesNamespace = "CampusMarket.Api.Features";

    private static readonly Assembly TestAssembly = typeof(ValidationTests).Assembly;

    private static PredicateList ValidatableTypes(Assembly assembly) =>
        Types.InAssembly(assembly).That().ImplementInterface(typeof(IValidatable));

    [Fact]
    public void Given_ValidatableTypes_When_CheckingNamespace_Then_ResideInFeatures()
    {
        // No not-empty check here: see the comment on the class and the canary tests below.
        var result = ValidatableTypes(ApiAssembly)
            .Should().ResideInNamespace(FeaturesNamespace)
            .GetResult();

        result.IsSuccessful.Should().BeTrue(
            "these IValidatable types are outside CampusMarket.Api.Features: {0}",
            string.Join(", ", result.FailingTypeNames ?? []));
    }

    [Fact]
    public void Given_ValidatableTypes_When_CheckingDeclaration_Then_AreSealed()
    {
        // No not-empty check here: see the comment on the class and the canary tests below.
        var result = ValidatableTypes(ApiAssembly)
            .Should().BeSealed()
            .GetResult();

        result.IsSuccessful.Should().BeTrue(
            "these IValidatable types are not sealed: {0}",
            string.Join(", ", result.FailingTypeNames ?? []));
    }

    [Fact]
    public void Given_UnsealedValidatableOutsideFeatures_When_CheckingNamespace_Then_RuleReportsIt()
    {
        var canaryTypes = ValidatableTypes(TestAssembly);

        canaryTypes.GetTypes().Should().ContainSingle(
            "ImplementInterface(typeof(IValidatable)) must find the canary type");

        var result = canaryTypes
            .Should().ResideInNamespace(FeaturesNamespace)
            .GetResult();

        result.IsSuccessful.Should().BeFalse("the canary type is outside CampusMarket.Api.Features");
        result.FailingTypeNames.Should().Equal(typeof(UnsealedValidatableOutsideFeatures).FullName);
    }

    [Fact]
    public void Given_UnsealedValidatableOutsideFeatures_When_CheckingDeclaration_Then_RuleReportsIt()
    {
        var canaryTypes = ValidatableTypes(TestAssembly);

        canaryTypes.GetTypes().Should().ContainSingle(
            "ImplementInterface(typeof(IValidatable)) must find the canary type");

        var result = canaryTypes
            .Should().BeSealed()
            .GetResult();

        result.IsSuccessful.Should().BeFalse("the canary type is not sealed");
        result.FailingTypeNames.Should().Equal(typeof(UnsealedValidatableOutsideFeatures).FullName);
    }
}

// Canary for the ValidationTests rules: deliberately not sealed and outside CampusMarket.Api.Features.
// It lives in the test assembly, so it never counts against the API rules.
internal class UnsealedValidatableOutsideFeatures : IValidatable
{
    public Dictionary<string, string[]> Validate() => [];
}
