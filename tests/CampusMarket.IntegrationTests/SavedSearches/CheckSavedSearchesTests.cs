using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Domain.Blocks;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Domain.Notifications;
using CampusMarket.Api.Domain.SavedSearches;
using CampusMarket.Api.Features.SavedSearches.CheckSavedSearches;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CampusMarket.IntegrationTests.SavedSearches;

// The check the SavedSearchAlertService runs, on PostgreSQL: new matches are recorded and announced once.
public sealed class CheckSavedSearchesTests : IntegrationTestBase
{
    private const string Title = "Calculator CĂSIO";
    private static readonly Guid AdminId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly DateTimeOffset CreatedAt = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);

    private readonly Member _ana = Member.Create("Ana Popescu", "ana@student.ro", CreatedAt).Value;
    private readonly Member _ion = Member.Create("Ion Ionescu", "ion@student.ro", CreatedAt).Value;
    private readonly Member _elena = Member.Create("Elena Radu", "elena@student.ro", CreatedAt).Value;

    private static SavedSearch CasioSearchOf(Member member) =>
        SavedSearch.Create(new SavedSearch.NewSavedSearch(member.Id, "casio", null, null, null, null, CreatedAt)).Value;

    private Listing CasioListing() => ExpiryListings.Active(_ion.Id, Title, Category.Electronics);

    private async Task<Result<int>> RunCheckAsync()
    {
        using var scope = Factory.Services.CreateScope();
        var handler = scope.ServiceProvider.GetRequiredService<ICommandHandler<CheckSavedSearchesCommand, int>>();
        return await handler.HandleAsync(new CheckSavedSearchesCommand(), CancellationToken.None);
    }

    private Task<List<Notification>> NotificationsAsync() =>
        QueryDbAsync(db => db.Set<Notification>().AsNoTracking().ToListAsync());

    private Task<List<SavedSearchMatch>> MatchesAsync() =>
        QueryDbAsync(db => db.Set<SavedSearchMatch>().AsNoTracking().ToListAsync());

    [Fact]
    public async Task Given_ListingPublishedAfterSearchWasSaved_When_Checking_Then_Returns1AndWritesNotificationAndMatch()
    {
        // Arrange
        var search = CasioSearchOf(_ana);
        var listing = CasioListing();
        await SeedAsync(_ana, _ion, search, listing);

        // Act
        var result = await RunCheckAsync();

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(1);

        var notification = (await NotificationsAsync()).Should().ContainSingle().Subject;
        notification.MemberId.Should().Be(_ana.Id);
        notification.Type.Should().Be(NotificationType.SavedSearchMatch);
        notification.Message.Should().Be($"New listing for your saved search: {Title}");
        notification.ListingId.Should().Be(listing.Id);
        notification.ReadAt.Should().BeNull();

        var match = (await MatchesAsync()).Should().ContainSingle().Subject;
        match.SavedSearchId.Should().Be(search.Id);
        match.ListingId.Should().Be(listing.Id);
        match.MatchedAt.Should().Be(notification.CreatedAt);
    }

    [Fact]
    public async Task Given_CheckAlreadyRan_When_CheckingAgain_Then_Returns0AndWritesNothingNew()
    {
        // Arrange: the first run announces the listing.
        await SeedAsync(_ana, _ion, CasioSearchOf(_ana), CasioListing());
        (await RunCheckAsync()).Value.Should().Be(1);

        // Act
        var result = await RunCheckAsync();

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(0);
        (await NotificationsAsync()).Should().ContainSingle();
        (await MatchesAsync()).Should().ContainSingle();
    }

    [Fact]
    public async Task Given_ListingThatMatchedWhenSearchWasSaved_When_Checking_Then_Returns0AndSendsNoNotification()
    {
        // Arrange
        var search = CasioSearchOf(_ana);
        var listing = CasioListing();
        var match = SavedSearchMatch.Create(search.Id, listing.Id, CreatedAt);
        await SeedAsync(_ana, _ion, search, listing, match);

        // Act
        var result = await RunCheckAsync();

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(0);
        (await NotificationsAsync()).Should().BeEmpty();
        (await MatchesAsync()).Should().ContainSingle().Which.Id.Should().Be(match.Id);
    }

    [Fact]
    public async Task Given_ListingFoundByTwoSearchesOfTheSameMember_When_Checking_Then_WritesTwoMatchesAndOneNotification()
    {
        // Arrange
        var byKeyword = CasioSearchOf(_ana);
        var byCategory = SavedSearch.Create(new SavedSearch.NewSavedSearch(_ana.Id, null, Category.Electronics, null, null, 100m, CreatedAt)).Value;
        var listing = CasioListing();
        await SeedAsync(_ana, _ion, byKeyword, byCategory, listing);

        // Act
        var result = await RunCheckAsync();

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(1);

        var notification = (await NotificationsAsync()).Should().ContainSingle().Subject;
        notification.MemberId.Should().Be(_ana.Id);
        notification.ListingId.Should().Be(listing.Id);

        var matches = await MatchesAsync();
        matches.Select(m => m.SavedSearchId).Should().BeEquivalentTo(new[] { byKeyword.Id, byCategory.Id });
        matches.Should().OnlyContain(m => m.ListingId == listing.Id);
    }

    [Fact]
    public async Task Given_SearchOfSuspendedMember_When_Checking_Then_Returns0AndWritesNothing()
    {
        // Arrange
        _ana.Suspend(AdminId, "Spam", null, DateTimeOffset.UtcNow.AddMinutes(-5));
        await SeedAsync(_ana, _ion, CasioSearchOf(_ana), CasioListing());

        // Act
        var result = await RunCheckAsync();

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(0);
        (await NotificationsAsync()).Should().BeEmpty();
        (await MatchesAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task Given_ListingOfSellerTheMemberBlocked_When_Checking_Then_NothingForThatMemberButTheOtherIsNotified()
    {
        // Arrange: Ana blocked Ion, Elena did not.
        var anasSearch = CasioSearchOf(_ana);
        var elenasSearch = CasioSearchOf(_elena);
        var listing = CasioListing();
        var block = MemberBlock.Create(_ana.Id, _ion.Id, CreatedAt).Value;
        await SeedAsync(_ana, _ion, _elena, anasSearch, elenasSearch, listing, block);

        // Act
        var result = await RunCheckAsync();

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(1);
        (await NotificationsAsync()).Should().ContainSingle().Which.MemberId.Should().Be(_elena.Id);
        (await MatchesAsync()).Should().ContainSingle().Which.SavedSearchId.Should().Be(elenasSearch.Id);
    }

    [Fact]
    public async Task Given_TwoMembersWithTheSameSearch_When_Checking_Then_EachGetsOneNotification()
    {
        // Arrange
        var listing = CasioListing();
        await SeedAsync(_ana, _ion, _elena, CasioSearchOf(_ana), CasioSearchOf(_elena), listing);

        // Act
        var result = await RunCheckAsync();

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(2);

        var notifications = await NotificationsAsync();
        notifications.Select(n => n.MemberId).Should().BeEquivalentTo(new[] { _ana.Id, _elena.Id });
        notifications.Should().OnlyContain(n => n.ListingId == listing.Id && n.Type == NotificationType.SavedSearchMatch);
        (await MatchesAsync()).Should().HaveCount(2);
    }
}
