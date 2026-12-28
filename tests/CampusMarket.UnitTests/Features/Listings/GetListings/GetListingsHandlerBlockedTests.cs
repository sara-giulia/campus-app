using CampusMarket.Api.Domain.Blocks;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Features.Listings.GetListings;
using CampusMarket.UnitTests.Fakes;

namespace CampusMarket.UnitTests.Features.Listings.GetListings;

public class GetListingsHandlerBlockedTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid ViewerId = new("11111111-1111-1111-1111-111111111111");
    private static readonly Guid BlockedSellerId = new("22222222-2222-2222-2222-222222222222");
    private static readonly Guid OtherSellerId = new("33333333-3333-3333-3333-333333333333");

    private static readonly Guid AdminId = new("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    private readonly FakeListingRepository _repository = new();
    private readonly FakeMemberBlockRepository _blocks = new();
    private readonly FakeMemberRepository _members = new();
    private readonly GetListingsHandler _handler;

    public GetListingsHandlerBlockedTests()
    {
        _handler = new GetListingsHandler(_repository, new FakeSemanticSearch(), _blocks, _members, new FakeListingTranslationRepository(), new FixedTimeProvider(Now));
    }

    [Fact]
    public async Task Given_ViewerBlockedASeller_When_Handling_Then_ExcludesThatSellerInTheFilter()
    {
        _blocks.Add(MemberBlock.Create(ViewerId, BlockedSellerId, Now).Value);

        var result = await _handler.HandleAsync(new GetListingsQuery(ViewerId: ViewerId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _repository.LastSearchFilter!.ExcludedSellerIds.Should().BeEquivalentTo([BlockedSellerId]);
    }

    [Fact]
    public async Task Given_ViewerBlockedASeller_When_Searching_Then_ExcludesThatSellerFromTheCandidates()
    {
        _blocks.Add(MemberBlock.Create(ViewerId, BlockedSellerId, Now).Value);

        var result = await _handler.HandleAsync(
            new GetListingsQuery(ViewerId: ViewerId, Search: "algebra"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _repository.LastCandidatesFilter!.ExcludedSellerIds.Should().BeEquivalentTo([BlockedSellerId]);
    }

    [Fact]
    public async Task Given_BlockedAndSuspendedSellers_When_Handling_Then_ExcludesBoth()
    {
        var suspended = Member.Create("Ion Ionescu", "ion@campus.ro", Now).Value;
        suspended.Suspend(AdminId, "Scam", Now.AddDays(1), Now);
        _members.Items[suspended.Id] = suspended;
        _blocks.Add(MemberBlock.Create(ViewerId, BlockedSellerId, Now).Value);

        var result = await _handler.HandleAsync(new GetListingsQuery(ViewerId: ViewerId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _repository.LastSearchFilter!.ExcludedSellerIds.Should().BeEquivalentTo([BlockedSellerId, suspended.Id]);
    }

    [Fact]
    public async Task Given_NoViewer_When_Handling_Then_ExcludesNobody()
    {
        _blocks.Add(MemberBlock.Create(ViewerId, BlockedSellerId, Now).Value);

        var result = await _handler.HandleAsync(new GetListingsQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _repository.LastSearchFilter!.ExcludedSellerIds.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_SomeoneElseBlockedTheSeller_When_Handling_Then_ExcludesNobody()
    {
        _blocks.Add(MemberBlock.Create(OtherSellerId, BlockedSellerId, Now).Value);

        var result = await _handler.HandleAsync(new GetListingsQuery(ViewerId: ViewerId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _repository.LastSearchFilter!.ExcludedSellerIds.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_SellerBlockedTheViewer_When_Handling_Then_ExcludesNobody()
    {
        _blocks.Add(MemberBlock.Create(BlockedSellerId, ViewerId, Now).Value);

        var result = await _handler.HandleAsync(new GetListingsQuery(ViewerId: ViewerId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _repository.LastSearchFilter!.ExcludedSellerIds.Should().BeEmpty();
    }
}
