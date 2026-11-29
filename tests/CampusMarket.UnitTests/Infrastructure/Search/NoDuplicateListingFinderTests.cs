using CampusMarket.Api.Common.Search;
using CampusMarket.Api.Infrastructure.Search;

namespace CampusMarket.UnitTests.Infrastructure.Search;

public class NoDuplicateListingFinderTests
{
    [Fact]
    public async Task Given_Candidates_When_Finding_Then_ReturnsNotCheckedWithNoMatches()
    {
        var finder = new NoDuplicateListingFinder();
        var candidates = new List<DuplicateCandidate> { new(Guid.NewGuid(), "Laptop Dell", null) };

        var check = await finder.FindAsync(new DuplicateText("Laptop Dell", null), candidates, CancellationToken.None);

        check.Should().BeSameAs(DuplicateCheck.NotChecked);
        check.Checked.Should().BeFalse();
        check.Matches.Should().BeEmpty();
    }
}
