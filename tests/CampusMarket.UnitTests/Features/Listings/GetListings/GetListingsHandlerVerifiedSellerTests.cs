using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Features.Listings.GetListings;
using CampusMarket.UnitTests.Fakes;

namespace CampusMarket.UnitTests.Features.Listings.GetListings;

public class GetListingsHandlerVerifiedSellerTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);

    private readonly Member _verifiedStudent = Member.Create("Verified Student", "ana@info.uaic.ro", Now).Value;
    private readonly Member _regularStudent = Member.Create("Regular Student", "dan@yahoo.com", Now).Value;
    private readonly Member _admin = Member.Register("Admin", "admin@yahoo.com", "hashed", Now, MemberRole.Admin).Value;
    private readonly FakeListingRepository _repository = new();
    private readonly FakeSemanticSearch _semanticSearch = new();
    private readonly FakeMemberRepository _members = new();
    private readonly MovableTimeProvider _clock = new(Now);
    private readonly Listing _fromVerified;
    private readonly Listing _fromRegular;
    private readonly Listing _fromAdmin;
    private readonly GetListingsHandler _handler;

    public GetListingsHandlerVerifiedSellerTests()
    {
        _members.Items[_verifiedStudent.Id] = _verifiedStudent;
        _members.Items[_regularStudent.Id] = _regularStudent;
        _members.Items[_admin.Id] = _admin;
        _fromVerified = Active(_verifiedStudent.Id, "Algebra book", Now.AddHours(-1));
        _fromRegular = Active(_regularStudent.Id, "Physics notes", Now.AddHours(-2));
        _fromAdmin = Active(_admin.Id, "Calculus manual", Now.AddHours(-3));
        _repository.VerifiedSellerIds.UnionWith([_verifiedStudent.Id, _admin.Id]);
        _handler = new GetListingsHandler(_repository, _semanticSearch, new FakeMemberBlockRepository(), _members, new FakeListingTranslationRepository(), _clock);
    }

    private Listing Active(Guid sellerId, string title, DateTimeOffset createdAt)
    {
        var listing = Listing.Create(new Listing.NewListing(sellerId, title, Category.Textbook, Condition.Good, 25m, createdAt)).Value;
        listing.Publish(Now.AddDays(30));
        _repository.Items[listing.Id] = listing;
        return listing;
    }

    [Fact]
    public async Task Given_NoFilter_When_Listing_Then_ItemsCarryTheSellerBadgePerSeller()
    {
        var result = await _handler.HandleAsync(new GetListingsQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Single(i => i.Id == _fromVerified.Id).SellerStudentVerified.Should().BeTrue();
        result.Value.Items.Single(i => i.Id == _fromAdmin.Id).SellerStudentVerified.Should().BeTrue();
        result.Value.Items.Single(i => i.Id == _fromRegular.Id).SellerStudentVerified.Should().BeFalse();
    }

    [Fact]
    public async Task Given_VerifiedSellerOnlyOn_When_Listing_Then_OnlyVerifiedAndAdminListingsRemain()
    {
        var result = await _handler.HandleAsync(new GetListingsQuery(VerifiedSellerOnly: true), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Select(i => i.Id).Should().BeEquivalentTo(new[] { _fromVerified.Id, _fromAdmin.Id });
        result.Value.TotalCount.Should().Be(2);
        _repository.LastSearchFilter!.VerifiedSellerOnly.Should().BeTrue();
    }

    [Fact]
    public async Task Given_VerifiedSellerOnlyOff_When_Listing_Then_AllListingsRemain()
    {
        var result = await _handler.HandleAsync(new GetListingsQuery(VerifiedSellerOnly: false), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.TotalCount.Should().Be(3);
        _repository.LastSearchFilter!.VerifiedSellerOnly.Should().BeFalse();
    }
}
