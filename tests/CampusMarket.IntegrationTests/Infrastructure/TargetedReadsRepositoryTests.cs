using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Infrastructure.Persistence;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CampusMarket.IntegrationTests.Infrastructure;

// The targeted reads of the EF Core repositories (GetByIdsAsync, GetActiveBySellerAsync, CountActiveReservationsAsync)
// on a database with several members and listings, so a wrong filter shows.
public sealed class TargetedReadsRepositoryTests : IntegrationTestBase
{
    private static readonly DateTimeOffset CreatedAt = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);

    private readonly Member _ana = Member.Create("Ana Popescu", "ana@student.ro", CreatedAt).Value;
    private readonly Member _ion = Member.Create("Ion Ionescu", "ion@student.ro", CreatedAt).Value;
    private readonly Member _maria = Member.Create("Maria Ionescu", "maria@student.ro", CreatedAt).Value;

    private static Listing NewListing(Guid sellerId, string title, DateTimeOffset createdAt, bool publish = true)
    {
        var listing = Listing.Create(new Listing.NewListing(sellerId, title, Category.Textbook, Condition.Good, 50m, createdAt)).Value;
        if (publish)
            listing.Publish(DateTimeOffset.UtcNow.AddDays(30).ToMicroseconds());
        return listing;
    }

    private AsyncServiceScope NewScope(out CampusMarketDbContext db)
    {
        var scope = Factory.Services.CreateAsyncScope();
        db = scope.ServiceProvider.GetRequiredService<CampusMarketDbContext>();
        return scope;
    }

    [Fact]
    public async Task Given_ThreeMembers_When_GettingByIds_Then_ReturnsOnlyTheRequestedExistingOnesNotTracked()
    {
        // Arrange
        await SeedAsync(_ana, _ion, _maria);
        await using var scope = NewScope(out var db);
        var repository = new EfMemberRepository(db);

        // Act
        var found = await repository.GetByIdsAsync([_ana.Id, _maria.Id, Guid.NewGuid()]);

        // Assert
        found.Select(m => m.Id).Should().BeEquivalentTo([_ana.Id, _maria.Id]);
        found.Single(m => m.Id == _maria.Id).Name.Should().Be("Maria Ionescu");
        db.ChangeTracker.Entries<Member>().Should().BeEmpty();
    }

    [Fact]
    public async Task Given_NoIds_When_GettingMembersByIds_Then_ReturnsEmpty()
    {
        // Arrange
        await SeedAsync(_ana);
        await using var scope = NewScope(out var db);

        // Act
        var found = await new EfMemberRepository(db).GetByIdsAsync([]);

        // Assert
        found.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_ListingsWithReservations_When_GettingByIds_Then_ReturnsTheRequestedOnesTrackedWithReservations()
    {
        // Arrange
        var first = NewListing(_ion.Id, "Manual POO", CreatedAt);
        first.Reserve(_ana.Id, CreatedAt);
        var second = NewListing(_ion.Id, "Calculator", CreatedAt);
        var third = NewListing(_maria.Id, "Lab coat", CreatedAt);
        await SeedAsync(_ana, _ion, _maria, first, second, third);
        await using var scope = NewScope(out var db);
        var repository = new EfListingRepository(db);

        // Act
        var found = await repository.GetByIdsAsync([first.Id, third.Id, Guid.NewGuid()]);

        // Assert
        found.Select(l => l.Id).Should().BeEquivalentTo([first.Id, third.Id]);
        found.Single(l => l.Id == first.Id).Reservations.Should().ContainSingle().Which.MemberId.Should().Be(_ana.Id);
        db.ChangeTracker.Entries<Listing>().Should().HaveCount(2);
    }

    [Fact]
    public async Task Given_NoIds_When_GettingListingsByIds_Then_ReturnsEmpty()
    {
        // Arrange
        await SeedAsync(_ion, NewListing(_ion.Id, "Manual POO", CreatedAt));
        await using var scope = NewScope(out var db);

        // Act
        var found = await new EfListingRepository(db).GetByIdsAsync([]);

        // Assert
        found.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_ListingsOfTwoSellersInAllStatuses_When_GettingActiveBySeller_Then_ReturnsOnlyTheirActiveNewestFirst()
    {
        // Arrange
        var old = NewListing(_ion.Id, "Old", CreatedAt);
        var recent = NewListing(_ion.Id, "Recent", CreatedAt.AddHours(2));
        var draft = NewListing(_ion.Id, "Draft", CreatedAt.AddHours(3), publish: false);
        var hidden = NewListing(_ion.Id, "Hidden", CreatedAt.AddHours(4));
        hidden.Hide();
        var reserved = NewListing(_ion.Id, "Reserved", CreatedAt.AddHours(5));
        reserved.Reserve(_ana.Id, CreatedAt);
        var foreign = NewListing(_maria.Id, "Foreign", CreatedAt.AddHours(6));
        await SeedAsync(_ana, _ion, _maria, old, recent, draft, hidden, reserved, foreign);
        await using var scope = NewScope(out var db);

        // Act
        var found = await new EfListingRepository(db).GetActiveBySellerAsync(_ion.Id);

        // Assert
        found.Select(l => l.Id).Should().Equal(recent.Id, old.Id);
        db.ChangeTracker.Entries<Listing>().Should().HaveCount(2);
    }

    [Fact]
    public async Task Given_ActiveListingsCreatedAtTheSameTime_When_GettingActiveBySeller_Then_OrdersById()
    {
        // Arrange
        var a = NewListing(_ion.Id, "A", CreatedAt);
        var b = NewListing(_ion.Id, "B", CreatedAt);
        await SeedAsync(_ion, a, b);
        await using var scope = NewScope(out var db);

        // Act
        var found = await new EfListingRepository(db).GetActiveBySellerAsync(_ion.Id);

        // Assert
        found.Select(l => l.Id).Should().Equal(new[] { a.Id, b.Id }.Order());
    }

    [Fact]
    public async Task Given_ReservationsInAllStatuses_When_CountingActiveReservations_Then_CountsOnlyTheMembersActiveOnes()
    {
        // Arrange
        var active1 = NewListing(_ion.Id, "Active one", CreatedAt);
        active1.Reserve(_ana.Id, CreatedAt);
        var active2 = NewListing(_maria.Id, "Active two", CreatedAt);
        active2.Reserve(_ana.Id, CreatedAt);
        var cancelled = NewListing(_ion.Id, "Cancelled", CreatedAt);
        cancelled.CancelReservation(cancelled.Reserve(_ana.Id, CreatedAt).Value.Id);
        var sold = NewListing(_ion.Id, "Sold", CreatedAt);
        sold.ConfirmSale(sold.Reserve(_ana.Id, CreatedAt).Value.Id, CreatedAt);
        var others = NewListing(_ion.Id, "Maria's", CreatedAt);
        others.Reserve(_maria.Id, CreatedAt);
        var free = NewListing(_ion.Id, "No reservation", CreatedAt);
        await SeedAsync(_ana, _ion, _maria, active1, active2, cancelled, sold, others, free);
        await using var scope = NewScope(out var db);
        var repository = new EfListingRepository(db);

        // Act
        var ana = await repository.CountActiveReservationsAsync(_ana.Id);
        var maria = await repository.CountActiveReservationsAsync(_maria.Id);
        var ion = await repository.CountActiveReservationsAsync(_ion.Id);

        // Assert
        ana.Should().Be(2);
        maria.Should().Be(1);
        ion.Should().Be(0);
        db.ChangeTracker.Entries<Listing>().Should().BeEmpty();
    }
}
