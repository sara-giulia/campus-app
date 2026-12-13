using CampusMarket.Api.Domain.Conversations;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Features.Conversations.SendMessage;
using CampusMarket.Api.Features.Conversations.StartConversation;
using CampusMarket.UnitTests.Fakes;

namespace CampusMarket.UnitTests.Features.Push;

public class ChatMessagePushTests
{
    private static readonly DateTimeOffset Now = PushContext.Now;

    private readonly PushContext _push = new();
    private readonly FakeConversationRepository _conversations = new();
    private readonly FakeListingRepository _listings = new();
    private readonly FakeMemberRepository _members = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly Member _buyer = Member.Create("Ana Popescu", "ana@student.ro", Now).Value;
    private readonly Listing _listing;

    public ChatMessagePushTests()
    {
        _listing = Listing.Create(new Listing.NewListing(Guid.NewGuid(), "Algebra book", Category.Textbook, Condition.Good, 25m, Now)).Value;
        _listing.Publish(Now.AddDays(30));
        _listings.AddAsync(_listing);
        _members.AddAsync(_buyer);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Given_Conversation_When_SendingAMessage_Then_PushesToTheOtherSideEvenIfPushFails(bool senderFails)
    {
        var conversation = Conversation.Start(_buyer.Id, _listing, "Mai e disponibil?", Now.AddMinutes(-5)).Value;
        await _conversations.AddAsync(conversation);
        _push.Subscribe(_buyer.Id, "buyer");
        _push.Subscribe(_listing.SellerId, "seller");
        if (senderFails)
            _push.Sender.Throw = new HttpRequestException("down");
        var handler = new SendMessageHandler(_conversations, new FakeMemberBlockRepository(), _members,
            new FakeMessageSpamDetector(), _unitOfWork, new FixedTimeProvider(Now), _push.Notifier);

        var result = await handler.HandleAsync(
            new SendMessageCommand(_listing.SellerId, conversation.Id, "Da"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _unitOfWork.SaveCount.Should().Be(1);
        var sent = _push.Sender.Sent.Should().ContainSingle().Subject;
        sent.MemberId.Should().Be(_buyer.Id);
        sent.Payload.Url.Should().Be($"/messages/{conversation.Id}");
    }

    [Fact]
    public async Task Given_FirstMessage_When_StartingAConversation_Then_PushesToTheSeller()
    {
        _push.Subscribe(_listing.SellerId);
        var handler = new StartConversationHandler(_listings, _members, _conversations, new FakeMemberBlockRepository(),
            new FakeMessageSpamDetector(), _unitOfWork, new FixedTimeProvider(Now), _push.Notifier);

        var result = await handler.HandleAsync(
            new StartConversationCommand(_buyer.Id, _listing.Id, "Salut"), CancellationToken.None);

        var sent = _push.Sender.Sent.Should().ContainSingle().Subject;
        sent.MemberId.Should().Be(_listing.SellerId);
        sent.Payload.Url.Should().Be($"/messages/{result.Value.ConversationId}");
    }
}
