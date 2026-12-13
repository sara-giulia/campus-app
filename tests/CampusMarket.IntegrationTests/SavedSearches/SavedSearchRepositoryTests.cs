using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Domain.SavedSearches;
using CampusMarket.Api.Infrastructure.Persistence;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CampusMarket.IntegrationTests.SavedSearches;

// The parts of EfSavedSearchRepository and of the SavedSearchMatches mapping that no endpoint answer shows,
// checked directly on the test database.
public sealed class SavedSearchRepositoryTests : IntegrationTestBase
{
    private static readonly DateTimeOffset CreatedAt = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);

    private readonly Member _ana = Member.Create("Ana Popescu", "ana@student.ro", CreatedAt).Value;
    private readonly Member _ion = Member.Create("Ion Ionescu", "ion@student.ro", CreatedAt).Value;

    private SavedSearch SearchOfAna(string keyword) =>
        SavedSearch.Create(new SavedSearch.NewSavedSearch(_ana.Id, keyword, null, null, null, null, CreatedAt)).Value;

    [Fact]
    public async Task Given_TwoSearchesWithMatchesAndOneWithout_When_GettingMatchedListingIds_Then_ReturnsEachOnesListingsAndLeavesOutTheThird()
    {
        // Arrange
        var first = SearchOfAna("manual");
        var second = SearchOfAna("calculator");
        var withoutMatches = SearchOfAna("notite");
        var manual = ExpiryListings.Active(_ion.Id, "Manual POO");
        var manualTwo = ExpiryListings.Active(_ion.Id, "Manual SO");
        var calculator = ExpiryListings.Active(_ion.Id, "Calculator Casio");
        await SeedAsync(_ana, _ion, first, second, withoutMatches, manual, manualTwo, calculator,
            SavedSearchMatch.Create(first.Id, manual.Id, CreatedAt),
            SavedSearchMatch.Create(first.Id, manualTwo.Id, CreatedAt),
            SavedSearchMatch.Create(second.Id, calculator.Id, CreatedAt));
        await using var scope = Factory.Services.CreateAsyncScope();
        var repository = new EfSavedSearchRepository(scope.ServiceProvider.GetRequiredService<CampusMarketDbContext>());

        // Act
        var matched = await repository.GetMatchedListingIdsAsync([first.Id, second.Id, withoutMatches.Id]);

        // Assert
        matched.Keys.Should().BeEquivalentTo(new[] { first.Id, second.Id });
        matched[first.Id].Should().BeEquivalentTo(new[] { manual.Id, manualTwo.Id });
        matched[second.Id].Should().ContainSingle().Which.Should().Be(calculator.Id);
        (await QueryDbAsync(db => db.Set<SavedSearchMatch>().CountAsync())).Should().Be(3);
    }

    [Fact]
    public async Task Given_SearchOfAnotherMember_When_GettingItForMe_Then_ReturnsNull()
    {
        // Arrange
        var search = SearchOfAna("manual");
        await SeedAsync(_ana, _ion, search);
        await using var scope = Factory.Services.CreateAsyncScope();
        var repository = new EfSavedSearchRepository(scope.ServiceProvider.GetRequiredService<CampusMarketDbContext>());

        // Act
        var found = await repository.GetForMemberAsync(_ion.Id, search.Id);

        // Assert
        found.Should().BeNull();
        (await QueryDbAsync(db => db.Set<SavedSearch>().AnyAsync(s => s.Id == search.Id))).Should().BeTrue();
    }

    [Fact]
    public async Task Given_MatchAlreadySaved_When_SavingASecondRowForTheSamePair_Then_ThrowsAndKeepsOneRow()
    {
        // Arrange
        var search = SearchOfAna("manual");
        var listing = ExpiryListings.Active(_ion.Id, "Manual POO");
        await SeedAsync(_ana, _ion, search, listing, SavedSearchMatch.Create(search.Id, listing.Id, CreatedAt));

        // Act
        var saveDuplicate = () => SeedAsync(SavedSearchMatch.Create(search.Id, listing.Id, CreatedAt.AddHours(1)));

        // Assert
        await saveDuplicate.Should().ThrowAsync<DbUpdateException>();
        (await QueryDbAsync(db => db.Set<SavedSearchMatch>().CountAsync())).Should().Be(1);
    }
}
