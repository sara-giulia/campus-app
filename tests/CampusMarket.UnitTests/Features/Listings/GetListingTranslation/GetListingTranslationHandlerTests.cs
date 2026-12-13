using CampusMarket.Api.Common.Translation;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Domain.Translations;
using CampusMarket.Api.Features.Listings.GetListingTranslation;
using CampusMarket.UnitTests.Fakes;

namespace CampusMarket.UnitTests.Features.Listings.GetListingTranslation;

public class GetListingTranslationHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 29, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid AdminId = new("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    private readonly Member _seller = Member.Create("Ion Ionescu", "ion@campus.ro", Now).Value;
    private readonly Member _stranger = Member.Create("Dan Popa", "dan@campus.ro", Now).Value;
    private readonly FakeListingRepository _listings = new();
    private readonly FakeMemberRepository _members = new();
    private readonly FakeListingTranslationRepository _translations = new();
    private readonly StubTranslator _translator = new();
    private readonly GetListingTranslationHandler _handler;

    public GetListingTranslationHandlerTests()
    {
        _members.Items[_seller.Id] = _seller;
        _members.Items[_stranger.Id] = _stranger;
        _handler = new GetListingTranslationHandler(_listings, _members, _translations, _translator, new FixedTimeProvider(Now));
    }

    private Listing Active(string title = "Manual de algebra", string? description = "Stare buna")
    {
        var listing = Listing.Create(new Listing.NewListing(_seller.Id, title, Category.Textbook, Condition.Good, 30m, Now, description)).Value;
        listing.Publish(Now.AddDays(30));
        _listings.Items[listing.Id] = listing;
        return listing;
    }

    private Listing Draft()
    {
        var listing = Listing.Create(new Listing.NewListing(_seller.Id, "Ciorna", Category.Textbook, Condition.Good, 30m, Now, "Text")).Value;
        _listings.Items[listing.Id] = listing;
        return listing;
    }

    private Task<Result<GetListingTranslationResponse>> Handle(
        Guid id, string? lang = "en", Guid? requester = null, bool isAdmin = false, bool onlyActive = false) =>
        _handler.HandleAsync(new GetListingTranslationQuery(id, lang, requester, isAdmin, onlyActive), CancellationToken.None);

    [Theory]
    [InlineData("xx")]
    [InlineData("")]
    [InlineData(null)]
    public async Task Given_UnsupportedLanguage_When_Handling_Then_ValidationErrorAndTranslatorNotCalled(string? lang)
    {
        var listing = Active();

        var result = await Handle(listing.Id, lang);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Translation.UnsupportedLanguage");
        result.Error.Message.Should().Be("Language must be en or ro.");
        result.Error.Type.Should().Be(ErrorType.Validation);
        _translator.CallCount.Should().Be(0);
    }

    [Theory]
    [InlineData("en")]
    [InlineData(" EN ")]
    [InlineData("En")]
    public async Task Given_LanguageInAnyForm_When_Handling_Then_IsNormalizedToEn(string lang)
    {
        var listing = Active();

        var result = await Handle(listing.Id, lang);

        result.IsSuccess.Should().BeTrue();
        result.Value.Language.Should().Be("en");
        _translator.Calls.Single().Target.Should().Be("en");
    }

    [Fact]
    public async Task Given_UnknownListing_When_Handling_Then_NotFound()
    {
        var result = await Handle(Guid.NewGuid());

        result.Error.Code.Should().Be("Listing.NotFound");
        result.Error.Type.Should().Be(ErrorType.NotFound);
        result.Error.Message.Should().Match("Listing '*' was not found.");
    }

    [Fact]
    public async Task Given_DraftAndStranger_When_Handling_Then_NotFound()
    {
        var draft = Draft();

        (await Handle(draft.Id, requester: null)).Error.Code.Should().Be("Listing.NotFound");
        (await Handle(draft.Id, requester: _stranger.Id)).Error.Code.Should().Be("Listing.NotFound");
        _translator.CallCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_DraftAndSellerOrAdmin_When_Handling_Then_Translates()
    {
        var draft = Draft();

        (await Handle(draft.Id, requester: _seller.Id)).IsSuccess.Should().BeTrue();
        (await Handle(draft.Id, requester: AdminId, isAdmin: true)).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Given_SuspendedSeller_When_HandlingAsStranger_Then_NotFoundButAdminSeesIt()
    {
        var listing = Active();
        _seller.Suspend(AdminId, "Scam", Now.AddDays(1), Now);

        (await Handle(listing.Id, requester: _stranger.Id)).Error.Code.Should().Be("Listing.NotFound");
        (await Handle(listing.Id, requester: AdminId, isAdmin: true)).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Given_OnlyActiveAndDraft_When_Handling_Then_NotActiveConflict()
    {
        var draft = Draft();

        var result = await Handle(draft.Id, requester: AdminId, isAdmin: true, onlyActive: true);

        result.Error.Code.Should().Be("Translation.NotActive");
        result.Error.Message.Should().Be("Only an active listing is translated ahead of time.");
        result.Error.Type.Should().Be(ErrorType.Conflict);
        _translator.CallCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_FirstCall_When_Handling_Then_TranslatesStoresAndReturns()
    {
        var listing = Active();

        var result = await Handle(listing.Id);

        result.IsSuccess.Should().BeTrue();
        _translator.Calls.Should().ContainSingle().Which.Should().Be(("Manual de algebra", "Stare buna", "en"));
        result.Value.Should().Be(new GetListingTranslationResponse(
            listing.Id, "en", "EN: Manual de algebra", "EN: Stare buna", "ro", false));

        var stored = _translations.Items.Should().ContainSingle().Subject;
        stored.ListingId.Should().Be(listing.Id);
        stored.TargetLanguage.Should().Be("en");
        stored.SourceLanguage.Should().Be("ro");
        stored.SourceHash.Should().Be(ListingTranslation.HashOf("Manual de algebra", "Stare buna"));
        stored.CreatedAt.Should().Be(Now);
    }

    [Fact]
    public async Task Given_SecondCall_When_Handling_Then_ServedFromCache()
    {
        var listing = Active();
        await Handle(listing.Id);

        var result = await Handle(listing.Id);

        result.Value.Title.Should().Be("EN: Manual de algebra");
        _translator.CallCount.Should().Be(1);
        _translations.Items.Should().HaveCount(1);
    }

    [Fact]
    public async Task Given_ListingEditedAfterTranslation_When_Handling_Then_TranslatesAgainAndReplacesRow()
    {
        var listing = Active();
        await Handle(listing.Id);
        listing.UpdateDetails(new Listing.ListingEdits("Manual de analiza", Category.Textbook, Condition.Good, 30m, "Stare buna"));

        var result = await Handle(listing.Id);

        _translator.CallCount.Should().Be(2);
        result.Value.Title.Should().Be("EN: Manual de analiza");
        var stored = _translations.Items.Should().ContainSingle().Subject;
        stored.SourceHash.Should().Be(ListingTranslation.HashOf("Manual de analiza", "Stare buna"));
    }

    [Fact]
    public async Task Given_SourceEqualsTarget_When_Handling_Then_ReturnsOriginalAndCachesIt()
    {
        var listing = Active("Algebra book", "Good condition");
        _translator.SourceLanguage = "EN";

        var first = await Handle(listing.Id);
        var second = await Handle(listing.Id);
        var third = await Handle(listing.Id);

        first.Value.Should().Be(new GetListingTranslationResponse(
            listing.Id, "en", "Algebra book", "Good condition", "en", true));
        second.Value.Should().Be(first.Value);
        third.Value.Should().Be(first.Value);
        _translator.CallCount.Should().Be(1);
        _translations.Items.Should().ContainSingle().Which.IsOriginal.Should().BeTrue();
    }

    [Fact]
    public async Task Given_StaleOriginalRow_When_Handling_Then_TranslatesAgain()
    {
        var listing = Active("Algebra book", "Good condition");
        _translator.SourceLanguage = "EN";
        await Handle(listing.Id);
        listing.UpdateDetails(new Listing.ListingEdits("Calculus book", Category.Textbook, Condition.Good, 30m, "Good condition"));
        _translator.SourceLanguage = "RO";

        var result = await Handle(listing.Id);

        _translator.CallCount.Should().Be(2);
        result.Value.IsOriginal.Should().BeFalse();
        result.Value.Title.Should().Be("EN: Calculus book");
    }

    [Fact]
    public async Task Given_NullDescription_When_Handling_Then_ResponseDescriptionIsNull()
    {
        var listing = Active("Algebra book", null);

        var result = await Handle(listing.Id);

        result.Value.Description.Should().BeNull();
    }

    [Fact]
    public async Task Given_TranslatorUnavailable_When_Handling_Then_UnavailableAndNothingSaved()
    {
        var listing = Active();
        _translator.Failure = _ => new TranslationUnavailableException("down");

        var result = await Handle(listing.Id);

        result.Error.Code.Should().Be("Translation.Unavailable");
        result.Error.Message.Should().Be("The translation is not available right now.");
        result.Error.Type.Should().Be(ErrorType.Unavailable);
        _translations.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_QuotaExceeded_When_Handling_Then_QuotaExceededAndNothingSaved()
    {
        var listing = Active();
        _translator.Failure = _ => new TranslationUnavailableException("quota", isQuotaExceeded: true);

        var result = await Handle(listing.Id);

        result.Error.Code.Should().Be("Translation.QuotaExceeded");
        result.Error.Message.Should().Be("The translation quota is used up.");
        result.Error.Type.Should().Be(ErrorType.Unavailable);
        _translations.Items.Should().BeEmpty();
    }
}
