using CampusMarket.Api.Domain.Blocks;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Features.Members.GetMembers;
using CampusMarket.UnitTests.Fakes;

namespace CampusMarket.UnitTests.Features.Members.GetMembers;

public class GetMembersHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid ViewerId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid AdminId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid OtherId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly Guid AvatarId = Guid.Parse("44444444-4444-4444-4444-444444444444");

    [Fact]
    public async Task Given_EmptyRepository_When_Handling_Then_ReturnsEmptyList()
    {
        var repository = new FakeMemberRepository();
        var handler = BuildHandler(repository);
        var query = AdminQuery();

        var result = await handler.HandleAsync(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().BeEmpty();
        result.Value.Count.Should().Be(0);
        repository.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_RepositoryWithTwoMembers_When_Handling_Then_ReturnsThemAndLeavesRepositoryUnchanged()
    {
        var repository = new FakeMemberRepository();
        var first = Seed(repository, "Ada", "ada@ubb.ro");
        var second = Seed(repository, "Bob", "bob@ubb.ro");
        var handler = BuildHandler(repository);
        var query = AdminQuery();

        var result = await handler.HandleAsync(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Count.Should().Be(2);
        result.Value.Items.Should().HaveCount(2);
        result.Value.Items.Select(i => i.Id).Should().BeEquivalentTo(new[] { first.Id, second.Id });
        repository.Items.Should().HaveCount(2);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Given_PageBelowOne_When_Handling_Then_ReturnsInvalidPageAndDoesNotSearch(int page)
    {
        var repository = new FakeMemberRepository();
        var handler = BuildHandler(repository);

        var result = await handler.HandleAsync(MemberQuery(page: page), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(new Error("Members.InvalidPage", "Page must be at least 1.", ErrorType.Validation));
        repository.SearchCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_PageOne_When_Handling_Then_SearchesPageOne()
    {
        var repository = new FakeMemberRepository();
        var handler = BuildHandler(repository);

        var result = await handler.HandleAsync(MemberQuery(page: 1), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        repository.LastSearchPage.Should().Be(1);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(101)]
    public async Task Given_PageSizeOutOfRange_When_Handling_Then_ReturnsInvalidPageSizeAndDoesNotSearch(int pageSize)
    {
        var repository = new FakeMemberRepository();
        var handler = BuildHandler(repository);

        var result = await handler.HandleAsync(MemberQuery(pageSize: pageSize), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(new Error(
            "Members.InvalidPageSize", "Page size must be between 1 and 100.", ErrorType.Validation));
        repository.SearchCount.Should().Be(0);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(100)]
    public async Task Given_PageSizeAtLimit_When_Handling_Then_SearchesWithThatPageSize(int pageSize)
    {
        var repository = new FakeMemberRepository();
        var handler = BuildHandler(repository);

        var result = await handler.HandleAsync(MemberQuery(pageSize: pageSize), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.PageSize.Should().Be(pageSize);
        repository.LastSearchPageSize.Should().Be(pageSize);
    }

    [Fact]
    public async Task Given_TextOf101Characters_When_Handling_Then_ReturnsQueryTooLongAndDoesNotSearch()
    {
        var repository = new FakeMemberRepository();
        var handler = BuildHandler(repository);

        var result = await handler.HandleAsync(MemberQuery(q: new string('a', 101)), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(new Error(
            "Members.QueryTooLong", "The search text must have at most 100 characters.", ErrorType.Validation));
        repository.SearchCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_TextOf100CharactersWithSpacesAround_When_Handling_Then_SearchesTrimmedText()
    {
        var repository = new FakeMemberRepository();
        var handler = BuildHandler(repository);
        var text = new string('a', 100);

        var result = await handler.HandleAsync(MemberQuery(q: "  " + text + "  "), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        repository.LastSearchFilter!.Text.Should().Be(text);
    }

    [Theory]
    [InlineData("unknown")]
    [InlineData("Name")]
    public async Task Given_UnknownSort_When_Handling_Then_ReturnsInvalidSortAndDoesNotSearch(string sort)
    {
        var repository = new FakeMemberRepository();
        var handler = BuildHandler(repository);

        var result = await handler.HandleAsync(MemberQuery(sort: sort), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(new Error(
            "Members.InvalidSort", "Sort must be name, name_desc, newest or oldest.", ErrorType.Validation));
        repository.SearchCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_Member_When_Searching_Then_LeavesOutSuspendedAndBlockedMembers()
    {
        var scene = BuildVisibilityScene();

        var result = await scene.Handler.HandleAsync(MemberQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Select(i => i.Id).Should().NotContain(new[] { scene.Suspended.Id, scene.Blocked.Id });
        scene.Members.LastSearchFilter!.ExcludedIds.Should()
            .BeEquivalentTo(new[] { scene.Suspended.Id, scene.Blocked.Id });
    }

    [Fact]
    public async Task Given_Member_When_Searching_Then_KeepsMemberBlockedBySomeoneElse()
    {
        var scene = BuildVisibilityScene();

        var result = await scene.Handler.HandleAsync(MemberQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Select(i => i.Id).Should()
            .BeEquivalentTo(new[] { scene.Visible.Id, scene.BlockedByOther.Id });
    }

    [Fact]
    public async Task Given_Member_When_Searching_Then_DoesNotMatchOrReturnEmails()
    {
        var scene = BuildVisibilityScene();

        var result = await scene.Handler.HandleAsync(MemberQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        scene.Members.LastSearchFilter!.MatchEmail.Should().BeFalse();
        result.Value.Items.Should().OnlyContain(i => i.Email == null);
    }

    [Fact]
    public async Task Given_Member_When_SearchingTextOnlyInAnEmail_Then_FindsNothing()
    {
        var repository = new FakeMemberRepository();
        Seed(repository, "Ada", "secret.mail@ubb.ro");
        var handler = BuildHandler(repository);

        var result = await handler.HandleAsync(MemberQuery(q: "secret"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().BeEmpty();
        result.Value.TotalCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_Admin_When_Searching_Then_ReturnsSuspendedAndBlockedMembers()
    {
        var scene = BuildVisibilityScene();

        var result = await scene.Handler.HandleAsync(AdminQuery(viewerId: ViewerId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Select(i => i.Id).Should().BeEquivalentTo(new[]
        {
            scene.Visible.Id, scene.Suspended.Id, scene.Blocked.Id, scene.BlockedByOther.Id
        });
        scene.Members.LastSearchFilter!.ExcludedIds.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_Admin_When_Searching_Then_MatchesAndReturnsEmails()
    {
        var scene = BuildVisibilityScene();

        var result = await scene.Handler.HandleAsync(AdminQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        scene.Members.LastSearchFilter!.MatchEmail.Should().BeTrue();
        result.Value.Items.Should().ContainSingle(i => i.Id == scene.Visible.Id)
            .Which.Email.Should().Be("visible@ubb.ro");
        result.Value.Items.Should().OnlyContain(i => i.Email != null);
    }

    [Fact]
    public async Task Given_Admin_When_SearchingPartOfAnEmail_Then_FindsItsMember()
    {
        var repository = new FakeMemberRepository();
        var ada = Seed(repository, "Ada", "secret.mail@ubb.ro");
        Seed(repository, "Bob", "bob@ubb.ro");
        var handler = BuildHandler(repository);

        var result = await handler.HandleAsync(AdminQuery(q: "secret"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().ContainSingle().Which.Id.Should().Be(ada.Id);
    }

    [Fact]
    public async Task Given_TextWithSpacesAround_When_Searching_Then_SendsTrimmedTextToFilter()
    {
        var repository = new FakeMemberRepository();
        var handler = BuildHandler(repository);

        var result = await handler.HandleAsync(MemberQuery(q: "  ada  "), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        repository.LastSearchFilter!.Text.Should().Be("ada");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Given_NoText_When_Searching_Then_SendsNullTextAndReturnsEveryMember(string? q)
    {
        var repository = new FakeMemberRepository();
        Seed(repository, "Ada", "ada@ubb.ro");
        Seed(repository, "Bob", "bob@ubb.ro");
        var handler = BuildHandler(repository);

        var result = await handler.HandleAsync(MemberQuery(q: q), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        repository.LastSearchFilter!.Text.Should().BeNull();
        result.Value.TotalCount.Should().Be(2);
    }

    [Fact]
    public async Task Given_TextInOtherCase_When_Searching_Then_MatchesName()
    {
        var repository = new FakeMemberRepository();
        var ada = Seed(repository, "Ada Lovelace", "ada@ubb.ro");
        Seed(repository, "Bob", "bob@ubb.ro");
        var handler = BuildHandler(repository);

        var result = await handler.HandleAsync(MemberQuery(q: "LOVE"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().ContainSingle().Which.Id.Should().Be(ada.Id);
    }

    [Theory]
    [InlineData("name", MemberSort.NameAsc)]
    [InlineData("name_desc", MemberSort.NameDesc)]
    [InlineData("newest", MemberSort.Newest)]
    [InlineData("oldest", MemberSort.Oldest)]
    [InlineData(null, MemberSort.NameAsc)]
    public async Task Given_Sort_When_Searching_Then_SendsMappedSortToFilter(string? sort, MemberSort expected)
    {
        var repository = new FakeMemberRepository();
        var handler = BuildHandler(repository);

        var result = await handler.HandleAsync(MemberQuery(sort: sort), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        repository.LastSearchFilter!.Sort.Should().Be(expected);
    }

    [Theory]
    [InlineData("name", "Ada,Bob,Cy")]
    [InlineData("name_desc", "Cy,Bob,Ada")]
    [InlineData("newest", "Cy,Ada,Bob")]
    [InlineData("oldest", "Bob,Ada,Cy")]
    [InlineData(null, "Ada,Bob,Cy")]
    public async Task Given_Sort_When_Searching_Then_ItemsFollowIt(string? sort, string expectedNames)
    {
        var repository = new FakeMemberRepository();
        Seed(repository, "Bob", "bob@ubb.ro", Now);
        Seed(repository, "Ada", "ada@ubb.ro", Now.AddHours(1));
        Seed(repository, "Cy", "cy@ubb.ro", Now.AddHours(2));
        var handler = BuildHandler(repository);

        var result = await handler.HandleAsync(MemberQuery(sort: sort), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        string.Join(",", result.Value.Items.Select(i => i.Name)).Should().Be(expectedNames);
    }

    [Theory]
    [InlineData(1, "Al,Be")]
    [InlineData(2, "Ce,Di")]
    [InlineData(3, "Ed")]
    [InlineData(4, "")]
    public async Task Given_FiveMembers_When_SearchingPagesOfTwo_Then_ReturnsThatPageAndTheTotals(
        int page, string expectedNames)
    {
        var repository = new FakeMemberRepository();
        Seed(repository, "Al", "a@ubb.ro");
        Seed(repository, "Be", "b@ubb.ro");
        Seed(repository, "Ce", "c@ubb.ro");
        Seed(repository, "Di", "d@ubb.ro");
        Seed(repository, "Ed", "e@ubb.ro");
        var handler = BuildHandler(repository);

        var result = await handler.HandleAsync(MemberQuery(page: page, pageSize: 2), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        string.Join(",", result.Value.Items.Select(i => i.Name)).Should().Be(expectedNames);
        result.Value.Count.Should().Be(result.Value.Items.Count);
        result.Value.TotalCount.Should().Be(5);
        result.Value.TotalPages.Should().Be(3);
        result.Value.Page.Should().Be(page);
        result.Value.PageSize.Should().Be(2);
        repository.LastSearchPage.Should().Be(page);
    }

    [Fact]
    public async Task Given_NoMatch_When_Searching_Then_ReturnsZeroTotalPages()
    {
        var repository = new FakeMemberRepository();
        Seed(repository, "Ada", "ada@ubb.ro");
        var handler = BuildHandler(repository);

        var result = await handler.HandleAsync(MemberQuery(q: "zzz", pageSize: 2), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().BeEmpty();
        result.Value.Count.Should().Be(0);
        result.Value.TotalCount.Should().Be(0);
        result.Value.TotalPages.Should().Be(0);
    }

    [Fact]
    public async Task Given_MemberWithoutPicture_When_Searching_Then_ItemHasNullAvatarUrlAndMemberSince()
    {
        var repository = new FakeMemberRepository();
        var ada = Seed(repository, "Ada", "ada@ubb.ro", Now.AddDays(-3));
        var handler = BuildHandler(repository);

        var result = await handler.HandleAsync(MemberQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().ContainSingle().Which.Should()
            .Be(new GetMembersItem(ada.Id, "Ada", null, null, Now.AddDays(-3)));
    }

    [Fact]
    public async Task Given_MemberWithPicture_When_Searching_Then_ItemHasAvatarUrl()
    {
        var repository = new FakeMemberRepository();
        var ada = Seed(repository, "Ada", "ada@ubb.ro");
        ada.SetAvatar(AvatarId);
        var handler = BuildHandler(repository);

        var result = await handler.HandleAsync(MemberQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().ContainSingle().Which.AvatarUrl.Should()
            .Be($"/api/v1/members/{ada.Id}/avatar/{AvatarId}");
    }

    [Fact]
    public async Task Given_Members_When_Searching_Then_RepositoryIsUnchanged()
    {
        var scene = BuildVisibilityScene();
        var before = scene.Members.Items.Values.ToList();

        var result = await scene.Handler.HandleAsync(MemberQuery(q: "e"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        scene.Members.Items.Values.Should().Equal(before);
        scene.Members.UpdateCount.Should().Be(0);
        scene.Blocks.Items.Should().HaveCount(2);
    }

    private static GetMembersHandler BuildHandler(
        FakeMemberRepository? members = null, FakeMemberBlockRepository? blocks = null) =>
        new(members ?? new FakeMemberRepository(), blocks ?? new FakeMemberBlockRepository(), new FixedTimeProvider(Now));

    private static GetMembersQuery MemberQuery(
        string? q = null, int page = GetMembersQuery.DefaultPage, int pageSize = GetMembersQuery.DefaultPageSize,
        string? sort = null) =>
        new(ViewerId, false, q, page, pageSize, sort);

    private static GetMembersQuery AdminQuery(Guid? viewerId = null, string? q = null) =>
        new(viewerId ?? AdminId, true, q);

    private static Member Seed(FakeMemberRepository repository, string name, string email, DateTimeOffset? createdAt = null)
    {
        var member = Member.Create(name, email, createdAt ?? Now).Value;
        repository.Items[member.Id] = member;
        return member;
    }

    // Four members: one visible, one suspended now, one blocked by the viewer, one blocked by someone else.
    private static VisibilityScene BuildVisibilityScene()
    {
        var members = new FakeMemberRepository();
        var blocks = new FakeMemberBlockRepository();
        var visible = Seed(members, "Visible", "visible@ubb.ro");
        var suspended = Seed(members, "Suspended", "suspended@ubb.ro");
        suspended.Suspend(AdminId, "Scam attempts", Now.AddDays(7), Now);
        var blocked = Seed(members, "Blocked", "blocked@ubb.ro");
        blocks.Add(MemberBlock.Create(ViewerId, blocked.Id, Now).Value);
        var blockedByOther = Seed(members, "Other blocked", "other.blocked@ubb.ro");
        blocks.Add(MemberBlock.Create(OtherId, blockedByOther.Id, Now).Value);
        return new VisibilityScene(
            members, blocks, BuildHandler(members, blocks), visible, suspended, blocked, blockedByOther);
    }

    private sealed record VisibilityScene(
        FakeMemberRepository Members,
        FakeMemberBlockRepository Blocks,
        GetMembersHandler Handler,
        Member Visible,
        Member Suspended,
        Member Blocked,
        Member BlockedByOther);
}
