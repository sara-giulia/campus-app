using NetArchTest.Rules;

namespace CampusMarket.ArchitectureTests;

// Infrastructure implements the ports of Domain and Common; the slices in Features use those ports.
// A dependency from Infrastructure to Features would make the two layers depend on each other.
public class InfrastructureTests : ArchitectureTestBase
{
    [Fact]
    public void Given_InfrastructureTypes_When_CheckingDependencies_Then_DoNotDependOnFeatures()
    {
        var infrastructureTypes = Types.InAssembly(ApiAssembly)
            .That().ResideInNamespace("CampusMarket.Api.Infrastructure");

        infrastructureTypes.GetTypes().Should().NotBeEmpty(
            "the Infrastructure namespace must contain at least one type for this rule to be meaningful");

        var result = infrastructureTypes
            .Should().NotHaveDependencyOn("CampusMarket.Api.Features")
            .GetResult();

        result.IsSuccessful.Should().BeTrue(
            "these Infrastructure types depend on Features: {0}",
            string.Join(", ", result.FailingTypeNames ?? []));
    }
}
