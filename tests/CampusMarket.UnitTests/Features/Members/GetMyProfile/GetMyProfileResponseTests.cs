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

    [Fact]
    public void Given_MemberWithUniversityEmail_When_Mapping_Then_StudentVerifiedIsTrue()
    {
        var member = Member.Create("Ana", "ana@info.uaic.ro", Now).Value;

        var response = GetMyProfileResponse.From(member);

        response.StudentVerified.Should().BeTrue();
    }

    [Fact]
    public void Given_MemberWithNonUniversityEmail_When_Mapping_Then_StudentVerifiedIsFalse()
    {
        var member = BuildMember();

        var response = GetMyProfileResponse.From(member);

        response.StudentVerified.Should().BeFalse();
    }

    [Fact]
    public void Given_Admin_When_Mapping_Then_StudentVerifiedIsTrue()
    {
        var member = Member.Register("Admin", "admin@yahoo.com", "hashed", Now, MemberRole.Admin).Value;

        var response = GetMyProfileResponse.From(member);

        response.StudentVerified.Should().BeTrue();
    }
}
