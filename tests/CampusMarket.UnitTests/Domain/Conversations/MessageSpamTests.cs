using System.Reflection;
using CampusMarket.Api.Domain.Conversations;
using CampusMarket.Api.Domain.Listings;

namespace CampusMarket.UnitTests.Domain.Conversations;

public class MessageSpamTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid SellerId = new("11111111-1111-1111-1111-111111111111");
    private static readonly Guid BuyerId = new("22222222-2222-2222-2222-222222222222");

    // EF Core calls the parameterless constructor when it rehydrates a Message from the database;
    // this test invokes the same one so unit-test coverage reaches that line too (the integration
    // tests already hit it every time a conversation row is loaded).
    [Fact]
    public void Given_EfLikeConstruction_When_InvokingPrivateConstructor_Then_FieldsHaveTheirDefaults()
    {
        var ctor = typeof(Message).GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, Type.EmptyTypes)!;
        var message = (Message)ctor.Invoke(null);

        message.Text.Should().Be(string.Empty);
        message.SpamProbability.Should().BeNull();
        message.IsSuspicious.Should().BeFalse();
    }

    private static Message BuildMessage()
    {
        var listing = Listing.Create(new Listing.NewListing(SellerId, "Algebra book", Category.Textbook, Condition.Good, 25m, Now)).Value;
        listing.Publish(Now.AddDays(30));
        return Conversation.Start(BuyerId, listing, "Mai e disponibil?", Now).Value.Messages[0];
    }

    [Fact]
    public void Given_NewConversation_When_ReadingFirstMessage_Then_IsNotCheckedAndNotSuspicious()
    {
        var message = BuildMessage();

        var probability = message.SpamProbability;

        probability.Should().BeNull();
        message.IsSuspicious.Should().BeFalse();
    }

    [Fact]
    public void Given_NewMessage_When_RecordingSpamCheck_Then_SetsProbabilityAndSuspicious()
    {
        var message = BuildMessage();

        message.RecordSpamCheck(0.42, true);

        message.SpamProbability.Should().Be(0.42);
        message.IsSuspicious.Should().BeTrue();
    }

    [Fact]
    public void Given_CheckedMessage_When_RecordingSpamCheckAgain_Then_ReplacesBothValues()
    {
        var message = BuildMessage();
        message.RecordSpamCheck(0.42, true);

        message.RecordSpamCheck(0.1, false);

        message.SpamProbability.Should().Be(0.1);
        message.IsSuspicious.Should().BeFalse();
    }
}
