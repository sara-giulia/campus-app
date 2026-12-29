using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Features.Listings.GetListings;
using CampusMarket.UnitTests.Fakes;

namespace CampusMarket.UnitTests.Features.Listings.GetListings;

public class GetListingsHandlerSuspendedTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid AdminId = new("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    private readonly Member _suspendedSeller = Member.Create("Ion Ionescu", "ion@campus.ro", Now).Value;
    private readonly Member _otherSeller = Member.Create("Dan Popa", "dan@campus.ro", Now).Value;
    private readonly FakeListingRepository _repository = new();
    private readonly FakeMemberRepository _members = new();
    private readonly MovableTimeProvider _clock = new(Now);
    private readonly GetListingsHandler _handler;

    public GetListingsHandlerSuspendedTests()
    {
        _members.Items[_suspendedSeller.Id] = _suspendedSeller;
        _members.Items[_otherSeller.Id] = _otherSeller;
        _suspendedSeller.Suspend(AdminId, "Scam", Now.AddDays(1), Now);
        _handler = new GetListingsHandler(_repository, new FakeSemanticSearch(), new FakeMemberBlockRepository(), _members, new FakeListingTranslationRepository(), _clock);
    }

    [Fact]
    public async Task Given_SuspendedSeller_When_Listing_Then_OnlyThatSellerIsExcludedInTheFilter()
    {
        var result = await _handler.HandleAsync(new GetListingsQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _repository.LastSearchFilter!.ExcludedSellerIds.Should().BeEquivalentTo([_suspendedSeller.Id]);
    }

    [Fact]
    public async Task Given_SuspendedSeller_When_Searching_Then_OnlyThatSellerIsExcludedFromTheCandidates()
    {
        var result = await _handler.HandleAsync(new GetListingsQuery(Search: "algebra"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _repository.LastCandidatesFilter!.ExcludedSellerIds.Should().BeEquivalentTo([_suspendedSeller.Id]);
    }

    [Fact]
    public async Task Given_SuspensionOver_When_Listing_Then_NobodyIsExcluded()
    {
        _clock.Now = Now.AddDays(1);

        var result = await _handler.HandleAsync(new GetListingsQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _repository.LastSearchFilter!.ExcludedSellerIds.Should().BeEmpty();
    }
}
