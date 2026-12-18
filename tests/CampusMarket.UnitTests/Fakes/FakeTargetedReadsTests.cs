using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Members;

namespace CampusMarket.UnitTests.Fakes;

// The new targeted reads of the two fakes must behave like the EF Core repositories.
public class FakeTargetedReadsTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);

    private static Member NewMember(string name) => Member.Create(name, $"{name.ToLowerInvariant()}@campus.ro", Now).Value;

    private static Listing NewListing(Guid sellerId, string title, DateTimeOffset createdAt, bool publish = true)
    {
        var listing = Listing.Create(new Listing.NewListing(sellerId, title, Category.Textbook, Condition.Good, 25m, createdAt)).Value;
        if (publish)
            listing.Publish(Now.AddDays(30));
        return listing;
    }

    [Fact]
    public async Task Given_Members_When_GetByIds_Then_ReturnsOnlyTheExistingRequestedOnes()
    {
        var ana = NewMember("Ana");
        var dan = NewMember("Dan");
        var maria = NewMember("Maria");
        var members = new FakeMemberRepository();
        members.Items[ana.Id] = ana;
        members.Items[dan.Id] = dan;
        members.Items[maria.Id] = maria;

        var found = await members.GetByIdsAsync([ana.Id, maria.Id, Guid.NewGuid()]);

        found.Select(m => m.Id).Should().BeEquivalentTo([ana.Id, maria.Id]);
        members.GetAllCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_NoIds_When_GetMembersByIds_Then_ReturnsEmpty()
    {
        var ana = NewMember("Ana");
        var members = new FakeMemberRepository();
        members.Items[ana.Id] = ana;

        var found = await members.GetByIdsAsync([]);

        found.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_Members_When_GetAll_Then_CountsTheCall()
    {
        var members = new FakeMemberRepository();

        await members.GetAllAsync();

        members.GetAllCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_Listings_When_GetByIds_Then_ReturnsOnlyTheExistingRequestedOnes()
    {
        var sellerId = Guid.NewGuid();
        var first = NewListing(sellerId, "First", Now);
        var second = NewListing(sellerId, "Second", Now);
        var third = NewListing(sellerId, "Third", Now);
        var listings = new FakeListingRepository();
        foreach (var l in new[] { first, second, third })
            listings.Items[l.Id] = l;

        var found = await listings.GetByIdsAsync([first.Id, third.Id, Guid.NewGuid()]);

        found.Select(l => l.Id).Should().BeEquivalentTo([first.Id, third.Id]);
        listings.GetAllCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_NoIds_When_GetListingsByIds_Then_ReturnsEmpty()
    {
        var listing = NewListing(Guid.NewGuid(), "First", Now);
        var listings = new FakeListingRepository();
        listings.Items[listing.Id] = listing;

        var found = await listings.GetByIdsAsync([]);

        found.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_ListingsOfTwoSellersInAllStatuses_When_GetActiveBySeller_Then_ReturnsOnlyTheirActiveNewestFirst()
    {
        var seller = Guid.NewGuid();
        var other = Guid.NewGuid();
        var old = NewListing(seller, "Old", Now);
        var recent = NewListing(seller, "Recent", Now.AddHours(2));
        var draft = NewListing(seller, "Draft", Now.AddHours(3), publish: false);
        var hidden = NewListing(seller, "Hidden", Now.AddHours(4));
        hidden.Hide();
        var reserved = NewListing(seller, "Reserved", Now.AddHours(5));
        reserved.Reserve(Guid.NewGuid(), Now);
        var foreign = NewListing(other, "Foreign", Now.AddHours(6));
        var listings = new FakeListingRepository();
        foreach (var l in new[] { old, recent, draft, hidden, reserved, foreign })
            listings.Items[l.Id] = l;

        var found = await listings.GetActiveBySellerAsync(seller);

        found.Select(l => l.Id).Should().Equal(recent.Id, old.Id);
    }

    [Fact]
    public async Task Given_ActiveListingsCreatedAtTheSameTime_When_GetActiveBySeller_Then_OrdersById()
    {
        var seller = Guid.NewGuid();
        var a = NewListing(seller, "A", Now);
        var b = NewListing(seller, "B", Now);
        var listings = new FakeListingRepository();
        listings.Items[a.Id] = a;
        listings.Items[b.Id] = b;

        var found = await listings.GetActiveBySellerAsync(seller);

        found.Select(l => l.Id).Should().Equal(new[] { a.Id, b.Id }.Order());
    }

    [Fact]
    public async Task Given_ReservationsInAllStatuses_When_CountActiveReservations_Then_CountsOnlyTheMembersActiveOnes()
    {
        var seller = Guid.NewGuid();
        var buyer = Guid.NewGuid();
        var other = Guid.NewGuid();
        var active1 = NewListing(seller, "Active one", Now);
        active1.Reserve(buyer, Now);
        var active2 = NewListing(seller, "Active two", Now);
        active2.Reserve(buyer, Now);
        var cancelled = NewListing(seller, "Cancelled", Now);
        cancelled.CancelReservation(cancelled.Reserve(buyer, Now).Value.Id);
        var sold = NewListing(seller, "Sold", Now);
        sold.ConfirmSale(sold.Reserve(buyer, Now).Value.Id, Now);
        var others = NewListing(seller, "Other buyer", Now);
        others.Reserve(other, Now);
        var free = NewListing(seller, "No reservation", Now);
        var listings = new FakeListingRepository();
        foreach (var l in new[] { active1, active2, cancelled, sold, others, free })
            listings.Items[l.Id] = l;

        var count = await listings.CountActiveReservationsAsync(buyer);

        count.Should().Be(2);
        (await listings.CountActiveReservationsAsync(Guid.NewGuid())).Should().Be(0);
    }

    [Fact]
    public async Task Given_Listings_When_GetAll_Then_CountsTheCall()
    {
        var listings = new FakeListingRepository();

        await listings.GetAllAsync();

        listings.GetAllCount.Should().Be(1);
    }
}
