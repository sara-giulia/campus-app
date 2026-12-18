using CampusMarket.Api.Domain.Blocks;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Features.Blocks.GetMyBlocked;
using CampusMarket.UnitTests.Fakes;

namespace CampusMarket.UnitTests.Features.Blocks.GetMyBlocked;

// The handler loads only the members the caller blocked.
public class GetMyBlockedHandlerTargetedLoadTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);

    private static Member NewMember(string name) => Member.Create(name, $"{name.ToLowerInvariant()}@campus.ro", Now).Value;

    [Fact]
    public async Task Given_ManyMembersAndBlocksOfOthers_When_Handling_Then_ReturnsOnlyMyBlockedWithoutLoadingEveryone()
    {
        var me = NewMember("Ion");
        var ana = NewMember("Ana");
        var dan = NewMember("Dan");
        var maria = NewMember("Maria");
        var radu = NewMember("Radu");
        var members = new FakeMemberRepository();
        foreach (var m in new[] { me, ana, dan, maria, radu })
            members.Items[m.Id] = m;
        var blocks = new FakeMemberBlockRepository();
        blocks.Add(MemberBlock.Create(me.Id, ana.Id, Now).Value);
        blocks.Add(MemberBlock.Create(me.Id, maria.Id, Now.AddMinutes(3)).Value);
        blocks.Add(MemberBlock.Create(dan.Id, radu.Id, Now.AddMinutes(4)).Value);
        blocks.Add(MemberBlock.Create(radu.Id, me.Id, Now.AddMinutes(5)).Value);
        var handler = new GetMyBlockedHandler(blocks, members);

        var result = await handler.HandleAsync(new GetMyBlockedQuery(me.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Select(i => (i.MemberId, i.Name)).Should().Equal(
            (maria.Id, "Maria"),
            (ana.Id, "Ana"));
        members.GetAllCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_NoBlocks_When_Handling_Then_ReturnsEmptyList()
    {
        var me = NewMember("Ion");
        var members = new FakeMemberRepository();
        members.Items[me.Id] = me;
        var handler = new GetMyBlockedHandler(new FakeMemberBlockRepository(), members);

        var result = await handler.HandleAsync(new GetMyBlockedQuery(me.Id), CancellationToken.None);

        result.Value.Items.Should().BeEmpty();
        members.GetAllCount.Should().Be(0);
    }
}
