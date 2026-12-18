using CampusMarket.Api.Domain.Conversations;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Features.Conversations.GetMyConversations;
using CampusMarket.UnitTests.Fakes;

namespace CampusMarket.UnitTests.Features.Conversations.GetMyConversations;

// The handler loads only the listings and the other participants of the member's conversations.
public class GetMyConversationsHandlerTargetedLoadTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);

    private static Member NewMember(string name) => Member.Create(name, $"{name.ToLowerInvariant()}@campus.ro", Now).Value;

    private static Listing NewListing(Guid sellerId, string title)
    {
        var listing = Listing.Create(new Listing.NewListing(sellerId, title, Category.Textbook, Condition.Good, 25m, Now)).Value;
        listing.Publish(Now.AddDays(30));
        return listing;
    }

    [Fact]
    public async Task Given_ManyUnrelatedListingsMembersAndConversations_When_Handling_Then_ReturnsOnlyMineWithoutLoadingEverything()
    {
        var me = NewMember("Ana");
        var ion = NewMember("Ion");
        var dan = NewMember("Dan");
        var maria = NewMember("Maria");
        var radu = NewMember("Radu");
        var members = new FakeMemberRepository();
        foreach (var m in new[] { me, ion, dan, maria, radu })
            members.Items[m.Id] = m;

        var ionBook = NewListing(ion.Id, "Ion's book");
        var danCoat = NewListing(dan.Id, "Dan's coat");
        var otherBook = NewListing(maria.Id, "Maria's book");
        var listings = new FakeListingRepository();
        foreach (var l in new[] { ionBook, danCoat, otherBook })
            listings.Items[l.Id] = l;

        // Two with me (one as buyer, one as seller on my own listing), two between strangers.
        var myOwn = NewListing(me.Id, "My own book");
        listings.Items[myOwn.Id] = myOwn;
        var asBuyer = Conversation.Start(me.Id, ionBook, "Is it available?", Now).Value;
        var asSeller = Conversation.Start(dan.Id, myOwn, "Still for sale?", Now.AddMinutes(5)).Value;
        var strangers = Conversation.Start(radu.Id, otherBook, "Hello", Now.AddMinutes(9)).Value;
        var strangersToo = Conversation.Start(radu.Id, danCoat, "Hello again", Now.AddMinutes(10)).Value;
        var conversations = new FakeConversationRepository();
        foreach (var c in new[] { asBuyer, asSeller, strangers, strangersToo })
            conversations.Items.Add(c);
        var handler = new GetMyConversationsHandler(conversations, listings, members);

        var result = await handler.HandleAsync(new GetMyConversationsQuery(me.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Count.Should().Be(2);
        result.Value.Items.Select(i => (i.Id, i.ListingTitle, i.OtherMemberId, i.OtherMemberName)).Should().Equal(
            (asSeller.Id, "My own book", dan.Id, "Dan"),
            (asBuyer.Id, "Ion's book", ion.Id, "Ion"));
        listings.GetAllCount.Should().Be(0);
        members.GetAllCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_TwoConversationsOnTheSameListingWithTheSameBuyer_When_Handling_Then_BothItemsAreReturned()
    {
        var me = NewMember("Ana");
        var ion = NewMember("Ion");
        var members = new FakeMemberRepository();
        members.Items[me.Id] = me;
        members.Items[ion.Id] = ion;
        var book = NewListing(ion.Id, "Ion's book");
        var coat = NewListing(ion.Id, "Ion's coat");
        var listings = new FakeListingRepository();
        listings.Items[book.Id] = book;
        listings.Items[coat.Id] = coat;
        var conversations = new FakeConversationRepository();
        conversations.Items.Add(Conversation.Start(me.Id, book, "Book?", Now).Value);
        conversations.Items.Add(Conversation.Start(me.Id, coat, "Coat?", Now.AddMinutes(1)).Value);
        var handler = new GetMyConversationsHandler(conversations, listings, members);

        var result = await handler.HandleAsync(new GetMyConversationsQuery(me.Id), CancellationToken.None);

        result.Value.Items.Select(i => i.ListingTitle).Should().Equal("Ion's coat", "Ion's book");
        result.Value.Items.Should().OnlyContain(i => i.OtherMemberName == "Ion");
    }
}
