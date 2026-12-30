using System.Reflection;
using CampusMarket.Api.Domain.Offers;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Conversations;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Features.Conversations.GetConversation;
using CampusMarket.UnitTests.Fakes;

namespace CampusMarket.UnitTests.Features.Conversations.GetConversation;

public class GetConversationHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);

    private static Member BuildSeller() =>
        Member.Create("Ion Ionescu", "ion@campus.ro", Now).Value;

    private static Member BuildBuyer() =>
        Member.Create("Ana Pop", "ana@campus.ro", Now).Value;

    private static Member BuildOtherMember() =>
        Member.Create("Dan Popa", "dan@campus.ro", Now).Value;

    private static Listing BuildActiveListing(Guid sellerId)
    {
        var listing = Listing.Create(new Listing.NewListing(sellerId, "Algebra book", Category.Textbook, Condition.Good, 25m, Now)).Value;
        listing.Publish(Now.AddDays(30));
        return listing;
    }

    private static Conversation BuildConversationWithThreeMessages(Guid buyerId, Guid sellerId, Listing listing)
    {
        var conversation = Conversation.Start(buyerId, listing, "Mai e disponibil?", Now).Value;
        conversation.Send(sellerId, "Da, este", Now.AddMinutes(5));
        conversation.Send(buyerId, "Il iau maine", Now.AddMinutes(10));
        return conversation;
    }

    private static GetConversationHandler BuildHandler(
        FakeConversationRepository conversations,
        FakeListingRepository listings,
        FakeMemberRepository members) =>
        new(conversations, listings, members, new FakeOfferRepository());

    [Fact]
    public async Task Given_Buyer_When_Handling_Then_ReturnsConversationWithMessagesInNumberOrder()
    {
        var seller = BuildSeller();
        var buyer = BuildBuyer();
        var listing = BuildActiveListing(seller.Id);
        var conversation = BuildConversationWithThreeMessages(buyer.Id, seller.Id, listing);
        var conversations = new FakeConversationRepository();
        conversations.Items.Add(conversation);
        var listings = new FakeListingRepository();
        listings.Items[listing.Id] = listing;
        var members = new FakeMemberRepository();
        members.Items[seller.Id] = seller;
        members.Items[buyer.Id] = buyer;
        var handler = BuildHandler(conversations, listings, members);
        var query = new GetConversationQuery(buyer.Id, conversation.Id);

        var result = await handler.HandleAsync(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Id.Should().Be(conversation.Id);
        result.Value.ListingId.Should().Be(listing.Id);
        result.Value.ListingTitle.Should().Be("Algebra book");
        result.Value.ListingPrice.Should().Be(25m);
        result.Value.ListingStatus.Should().Be(ListingStatus.Active);
        result.Value.SellerId.Should().Be(seller.Id);
        result.Value.SellerName.Should().Be("Ion Ionescu");
        result.Value.BuyerId.Should().Be(buyer.Id);
        result.Value.BuyerName.Should().Be("Ana Pop");
        result.Value.CreatedAt.Should().Be(Now);
        result.Value.Messages.Select(m => m.Number).Should().Equal(1, 2, 3);
        result.Value.Messages.Select(m => m.Id).Should().Equal(conversation.Messages.Select(m => m.Id));
        result.Value.Messages.Select(m => m.SenderId).Should().Equal(buyer.Id, seller.Id, buyer.Id);
        result.Value.Messages.Select(m => m.Text).Should().Equal("Mai e disponibil?", "Da, este", "Il iau maine");
        result.Value.Messages.Select(m => m.SentAt).Should().Equal(Now, Now.AddMinutes(5), Now.AddMinutes(10));
        conversations.Items.Should().ContainSingle();
        conversation.Messages.Should().HaveCount(3);
        listings.Items.Should().HaveCount(1);
        members.Items.Should().HaveCount(2);
    }

    [Fact]
    public async Task Given_Seller_When_Handling_Then_ReturnsConversationWithMessagesInNumberOrder()
    {
        var seller = BuildSeller();
        var buyer = BuildBuyer();
        var listing = BuildActiveListing(seller.Id);
        var conversation = BuildConversationWithThreeMessages(buyer.Id, seller.Id, listing);
        var conversations = new FakeConversationRepository();
        conversations.Items.Add(conversation);
        var listings = new FakeListingRepository();
        listings.Items[listing.Id] = listing;
        var members = new FakeMemberRepository();
        members.Items[seller.Id] = seller;
        members.Items[buyer.Id] = buyer;
        var handler = BuildHandler(conversations, listings, members);
        var query = new GetConversationQuery(seller.Id, conversation.Id);

        var result = await handler.HandleAsync(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Id.Should().Be(conversation.Id);
        result.Value.ListingId.Should().Be(listing.Id);
        result.Value.ListingTitle.Should().Be("Algebra book");
        result.Value.SellerId.Should().Be(seller.Id);
        result.Value.SellerName.Should().Be("Ion Ionescu");
        result.Value.BuyerId.Should().Be(buyer.Id);
        result.Value.BuyerName.Should().Be("Ana Pop");
        result.Value.CreatedAt.Should().Be(Now);
        result.Value.Messages.Select(m => m.Number).Should().Equal(1, 2, 3);
        result.Value.Messages.Select(m => m.Text).Should().Equal("Mai e disponibil?", "Da, este", "Il iau maine");
        conversations.Items.Should().ContainSingle();
        conversation.Messages.Should().HaveCount(3);
        listings.Items.Should().HaveCount(1);
        members.Items.Should().HaveCount(2);
    }

    [Fact]
    public async Task Given_OtherMember_When_Handling_Then_ReturnsForbidden()
    {
        var seller = BuildSeller();
        var buyer = BuildBuyer();
        var other = BuildOtherMember();
        var listing = BuildActiveListing(seller.Id);
        var conversation = BuildConversationWithThreeMessages(buyer.Id, seller.Id, listing);
        var conversations = new FakeConversationRepository();
        conversations.Items.Add(conversation);
        var listings = new FakeListingRepository();
        listings.Items[listing.Id] = listing;
        var members = new FakeMemberRepository();
        members.Items[seller.Id] = seller;
        members.Items[buyer.Id] = buyer;
        members.Items[other.Id] = other;
        var handler = BuildHandler(conversations, listings, members);
        var query = new GetConversationQuery(other.Id, conversation.Id);

        var result = await handler.HandleAsync(query, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        result.Error.Code.Should().Be("Conversation.NotParticipant");
        result.Error.Message.Should().Be("Only the buyer and the seller can read this conversation.");
        conversations.Items.Should().ContainSingle();
        conversation.Messages.Should().HaveCount(3);
        listings.Items.Should().HaveCount(1);
        members.Items.Should().HaveCount(3);
    }

    [Fact]
    public async Task Given_UnknownConversation_When_Handling_Then_ReturnsNotFound()
    {
        var buyer = BuildBuyer();
        var conversationId = Guid.NewGuid();
        var conversations = new FakeConversationRepository();
        var listings = new FakeListingRepository();
        var members = new FakeMemberRepository();
        members.Items[buyer.Id] = buyer;
        var handler = BuildHandler(conversations, listings, members);
        var query = new GetConversationQuery(buyer.Id, conversationId);

        var result = await handler.HandleAsync(query, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.NotFound);
        result.Error.Code.Should().Be("Conversation.NotFound");
        result.Error.Message.Should().Be($"Conversation '{conversationId}' was not found.");
        conversations.Items.Should().BeEmpty();
        listings.Items.Should().BeEmpty();
        members.Items.Should().HaveCount(1);
    }

    [Fact]
    public async Task Given_OffersOnTwoBuyersAndTwoListings_When_Handling_Then_ReturnsOnlyOffersOfThisListingAndBuyerOldestFirst()
    {
        var seller = BuildSeller();
        var buyer = BuildBuyer();
        var otherBuyer = BuildOtherMember();
        var listing = BuildActiveListing(seller.Id);
        var otherListing = BuildActiveListing(seller.Id);
        var conversation = BuildConversationWithThreeMessages(buyer.Id, seller.Id, listing);
        var first = Offer.Make(listing, buyer.Id, 20m, Now.AddMinutes(1)).Value;
        var second = first.Counter(seller.Id, listing, 24m, Now.AddMinutes(2)).Value;
        var third = second.Counter(buyer.Id, listing, 22m, Now.AddMinutes(3)).Value;
        third.Reject(seller.Id, Now.AddMinutes(4));
        var offers = new FakeOfferRepository();
        // Added out of order on purpose: the handler returns them oldest first.
        offers.Add(third);
        offers.Add(Offer.Make(listing, otherBuyer.Id, 10m, Now.AddMinutes(1)).Value);
        offers.Add(Offer.Make(otherListing, buyer.Id, 5m, Now.AddMinutes(1)).Value);
        offers.Add(first);
        offers.Add(second);
        var conversations = new FakeConversationRepository();
        conversations.Items.Add(conversation);
        var listings = new FakeListingRepository();
        listings.Items[listing.Id] = listing;
        var members = new FakeMemberRepository();
        members.Items[seller.Id] = seller;
        members.Items[buyer.Id] = buyer;
        var handler = new GetConversationHandler(conversations, listings, members, offers);

        var result = await handler.HandleAsync(new GetConversationQuery(seller.Id, conversation.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Offers.Select(o => o.Id).Should().Equal(first.Id, second.Id, third.Id);
        result.Value.Offers.Select(o => o.Amount).Should().Equal(20m, 24m, 22m);
        result.Value.Offers.Select(o => o.Status).Should().Equal(OfferStatus.Countered, OfferStatus.Countered, OfferStatus.Rejected);
        result.Value.Offers.Select(o => o.ProposedById).Should().Equal(buyer.Id, seller.Id, buyer.Id);
        result.Value.Offers.Select(o => o.ParentOfferId).Should().Equal(null, first.Id, second.Id);
        result.Value.Offers.Select(o => o.CreatedAt).Should().Equal(Now.AddMinutes(1), Now.AddMinutes(2), Now.AddMinutes(3));
        result.Value.Offers.Select(o => o.RespondedAt).Should().Equal(Now.AddMinutes(2), Now.AddMinutes(3), Now.AddMinutes(4));
        result.Value.Offers.Should().OnlyContain(o => o.ListingId == listing.Id && o.BuyerId == buyer.Id && o.SellerId == seller.Id);
        result.Value.Messages.Should().HaveCount(3);
    }

    [Fact]
    public async Task Given_NoOffers_When_Handling_Then_ReturnsEmptyOffers()
    {
        var seller = BuildSeller();
        var buyer = BuildBuyer();
        var listing = BuildActiveListing(seller.Id);
        var conversation = BuildConversationWithThreeMessages(buyer.Id, seller.Id, listing);
        var conversations = new FakeConversationRepository();
        conversations.Items.Add(conversation);
        var listings = new FakeListingRepository();
        listings.Items[listing.Id] = listing;
        var members = new FakeMemberRepository();
        members.Items[seller.Id] = seller;
        members.Items[buyer.Id] = buyer;
        var handler = BuildHandler(conversations, listings, members);

        var result = await handler.HandleAsync(new GetConversationQuery(buyer.Id, conversation.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Offers.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_ListingPriceIsNull_When_Handling_Then_ReturnsNullListingPrice()
    {
        var seller = BuildSeller();
        var buyer = BuildBuyer();
        var listing = BuildActiveListing(seller.Id);
        var conversation = BuildConversationWithThreeMessages(buyer.Id, seller.Id, listing);
        // Conversation.Open refuses a non-Active/Reserved listing (which must have a Price), so a
        // listing with a null Price is only reachable by forcing the state. This test covers the
        // listing.Price?.Amount null branch the handler keeps as a defence.
        typeof(Listing).GetProperty(nameof(Listing.Price), BindingFlags.Instance | BindingFlags.Public)!
            .SetValue(listing, null);
        var conversations = new FakeConversationRepository();
        conversations.Items.Add(conversation);
        var listings = new FakeListingRepository();
        listings.Items[listing.Id] = listing;
        var members = new FakeMemberRepository();
        members.Items[seller.Id] = seller;
        members.Items[buyer.Id] = buyer;
        var handler = BuildHandler(conversations, listings, members);

        var result = await handler.HandleAsync(new GetConversationQuery(buyer.Id, conversation.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.ListingPrice.Should().BeNull();
    }

    [Fact]
    public async Task Given_SuspiciousMessage_When_Handling_Then_OnlyThatMessageIsSuspicious()
    {
        var seller = BuildSeller();
        var buyer = BuildBuyer();
        var listing = BuildActiveListing(seller.Id);
        var conversation = BuildConversationWithThreeMessages(buyer.Id, seller.Id, listing);
        conversation.Messages[1].RecordSpamCheck(0.7, true);
        var conversations = new FakeConversationRepository();
        conversations.Items.Add(conversation);
        var listings = new FakeListingRepository();
        listings.Items[listing.Id] = listing;
        var members = new FakeMemberRepository();
        members.Items[seller.Id] = seller;
        members.Items[buyer.Id] = buyer;
        var handler = BuildHandler(conversations, listings, members);
        var query = new GetConversationQuery(buyer.Id, conversation.Id);

        var result = await handler.HandleAsync(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Messages.Select(m => m.IsSuspicious).Should().Equal(false, true, false);
        conversations.Items.Should().ContainSingle();
        conversation.Messages.Should().HaveCount(3);
    }

    private static Conversation BuildConversationWithTwoUnreadForSeller(Guid buyerId, Listing listing)
    {
        var conversation = Conversation.Start(buyerId, listing, "Mai e disponibil?", Now).Value;
        conversation.Send(buyerId, "Il iau maine", Now.AddMinutes(5));
        return conversation;
    }

    [Fact]
    public async Task Given_TwoBuyerMessages_When_SellerReads_Then_UnreadCountIsTwoAndMarkIsUnchanged()
    {
        var seller = BuildSeller();
        var buyer = BuildBuyer();
        var listing = BuildActiveListing(seller.Id);
        var conversation = BuildConversationWithTwoUnreadForSeller(buyer.Id, listing);
        var conversations = new FakeConversationRepository();
        conversations.Items.Add(conversation);
        var listings = new FakeListingRepository();
        listings.Items[listing.Id] = listing;
        var members = new FakeMemberRepository();
        members.Items[seller.Id] = seller;
        members.Items[buyer.Id] = buyer;
        var handler = BuildHandler(conversations, listings, members);
        var markBefore = conversation.SellerLastReadNumber;

        var result = await handler.HandleAsync(new GetConversationQuery(seller.Id, conversation.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.UnreadCount.Should().Be(2);
        markBefore.Should().Be(0);
        conversation.SellerLastReadNumber.Should().Be(markBefore);
        conversation.BuyerLastReadNumber.Should().Be(2);
        conversation.UnreadCountFor(seller.Id).Should().Be(2);
    }

    [Fact]
    public async Task Given_TwoBuyerMessages_When_BuyerReads_Then_UnreadCountIsZeroAndMarkIsUnchanged()
    {
        var seller = BuildSeller();
        var buyer = BuildBuyer();
        var listing = BuildActiveListing(seller.Id);
        var conversation = BuildConversationWithTwoUnreadForSeller(buyer.Id, listing);
        var conversations = new FakeConversationRepository();
        conversations.Items.Add(conversation);
        var listings = new FakeListingRepository();
        listings.Items[listing.Id] = listing;
        var members = new FakeMemberRepository();
        members.Items[seller.Id] = seller;
        members.Items[buyer.Id] = buyer;
        var handler = BuildHandler(conversations, listings, members);
        var markBefore = conversation.BuyerLastReadNumber;

        var result = await handler.HandleAsync(new GetConversationQuery(buyer.Id, conversation.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.UnreadCount.Should().Be(0);
        markBefore.Should().Be(2);
        conversation.BuyerLastReadNumber.Should().Be(markBefore);
        conversation.SellerLastReadNumber.Should().Be(0);
    }
}
