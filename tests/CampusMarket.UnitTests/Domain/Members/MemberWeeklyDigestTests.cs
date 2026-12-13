using CampusMarket.Api.Domain.Members;

namespace CampusMarket.UnitTests.Domain.Members;

public class MemberWeeklyDigestTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);

    private static Member BuildMember() => Member.Create("Ana Pop", "ana@student.ro", Now.AddDays(-30)).Value;

    private static Member BuildMemberWithDigestFrom(DateTimeOffset start)
    {
        var member = BuildMember();
        member.SetWeeklyDigest(true, start);
        return member;
    }

    [Fact]
    public void Given_DigestPeriod_When_Reading_Then_IsSevenDays()
    {
        var period = Member.DigestPeriod;

        period.Should().Be(TimeSpan.FromDays(7));
    }

    [Fact]
    public void Given_NewMember_When_Creating_Then_DigestIsOffWithoutPeriod()
    {
        var member = BuildMember();

        member.IsWeeklyDigestEnabled.Should().BeFalse();
        member.DigestPeriodStart.Should().BeNull();
    }

    [Fact]
    public void Given_DigestOff_When_TurningItOn_Then_IsOnAndPeriodStartsNow()
    {
        var member = BuildMember();

        member.SetWeeklyDigest(true, Now);

        member.IsWeeklyDigestEnabled.Should().BeTrue();
        member.DigestPeriodStart.Should().Be(Now);
    }

    [Fact]
    public void Given_DigestOn_When_TurningItOff_Then_IsOffWithoutPeriod()
    {
        var member = BuildMemberWithDigestFrom(Now.AddDays(-2));

        member.SetWeeklyDigest(false, Now);

        member.IsWeeklyDigestEnabled.Should().BeFalse();
        member.DigestPeriodStart.Should().BeNull();
    }

    [Fact]
    public void Given_DigestOn_When_TurningItOnAgain_Then_KeepsTheFirstStart()
    {
        var member = BuildMemberWithDigestFrom(Now.AddDays(-2));

        member.SetWeeklyDigest(true, Now);

        member.IsWeeklyDigestEnabled.Should().BeTrue();
        member.DigestPeriodStart.Should().Be(Now.AddDays(-2));
    }

    [Fact]
    public void Given_DigestOff_When_TurningItOffAgain_Then_StaysOffWithoutPeriod()
    {
        var member = BuildMember();

        member.SetWeeklyDigest(false, Now);

        member.IsWeeklyDigestEnabled.Should().BeFalse();
        member.DigestPeriodStart.Should().BeNull();
    }

    [Fact]
    public void Given_DigestOnForExactlySevenDays_When_CheckingIfDue_Then_IsDue()
    {
        var member = BuildMemberWithDigestFrom(Now.AddDays(-7));

        var due = member.IsDigestDue(Now);

        due.Should().BeTrue();
    }

    [Fact]
    public void Given_DigestOnForSevenDaysMinusOneTick_When_CheckingIfDue_Then_IsNotDue()
    {
        var member = BuildMemberWithDigestFrom(Now.AddDays(-7).AddTicks(1));

        var due = member.IsDigestDue(Now);

        due.Should().BeFalse();
    }

    [Fact]
    public void Given_DigestOnForMoreThanSevenDays_When_CheckingIfDue_Then_IsDue()
    {
        var member = BuildMemberWithDigestFrom(Now.AddDays(-20));

        var due = member.IsDigestDue(Now);

        due.Should().BeTrue();
    }

    [Fact]
    public void Given_DigestOff_When_CheckingIfDue_Then_IsNotDue()
    {
        var member = BuildMember();

        var due = member.IsDigestDue(Now.AddYears(1));

        due.Should().BeFalse();
    }

    [Fact]
    public void Given_DigestTurnedOffAfterAWeek_When_CheckingIfDue_Then_IsNotDue()
    {
        var member = BuildMemberWithDigestFrom(Now.AddDays(-20));
        member.SetWeeklyDigest(false, Now.AddDays(-1));

        var due = member.IsDigestDue(Now);

        due.Should().BeFalse();
    }

    [Fact]
    public void Given_DigestOn_When_StartingNextPeriod_Then_PeriodStartsNow()
    {
        var member = BuildMemberWithDigestFrom(Now.AddDays(-7));

        member.StartNextDigestPeriod(Now);

        member.DigestPeriodStart.Should().Be(Now);
        member.IsWeeklyDigestEnabled.Should().BeTrue();
        member.IsDigestDue(Now).Should().BeFalse();
    }

    [Fact]
    public void Given_DigestOff_When_StartingNextPeriod_Then_PeriodStaysEmpty()
    {
        var member = BuildMember();

        member.StartNextDigestPeriod(Now);

        member.DigestPeriodStart.Should().BeNull();
        member.IsWeeklyDigestEnabled.Should().BeFalse();
    }
}
