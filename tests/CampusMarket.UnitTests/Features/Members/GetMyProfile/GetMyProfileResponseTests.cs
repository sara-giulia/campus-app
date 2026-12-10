using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Features.Members.GetMyProfile;

namespace CampusMarket.UnitTests.Features.Members.GetMyProfile;

public class GetMyProfileResponseTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);

    private static Member BuildMember() => Member.Create("Ana Pop", "ana@student.ro", Now).Value;

    [Fact]
    public void Given_MemberWithDigestOn_When_Mapping_Then_WeeklyDigestEnabledIsTrue()
    {
        var member = BuildMember();
        member.SetWeeklyDigest(true, Now);

        var response = GetMyProfileResponse.From(member);

        response.WeeklyDigestEnabled.Should().BeTrue();
        response.Id.Should().Be(member.Id);
    }

    [Fact]
    public void Given_MemberWithDigestOff_When_Mapping_Then_WeeklyDigestEnabledIsFalse()
    {
        var member = BuildMember();

        var response = GetMyProfileResponse.From(member);

        response.WeeklyDigestEnabled.Should().BeFalse();
    }
}
