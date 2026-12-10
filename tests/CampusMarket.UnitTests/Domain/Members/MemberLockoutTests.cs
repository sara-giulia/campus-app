using CampusMarket.Api.Domain.Members;

namespace CampusMarket.UnitTests.Domain.Members;

public class MemberLockoutTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan Duration = TimeSpan.FromMinutes(15);
    private const int MaxAttempts = 5;

    private static Member BuildMember() =>
        Member.Register("Ana Pop", "ana@campus.ro", "hashed:secret12", Now.AddDays(-30)).Value;

    private static bool Fail(Member member, DateTimeOffset at) =>
        member.RecordFailedLogin(at, MaxAttempts, Window, Duration);

    // Four failures one minute apart, starting at Now: one short of the lock.
    private static Member BuildMemberWithFourFailures()
    {
        var member = BuildMember();
        Fail(member, Now);
        Fail(member, Now.AddMinutes(1));
        Fail(member, Now.AddMinutes(2));
        Fail(member, Now.AddMinutes(3));
        return member;
    }

    private static Member BuildLockedMember()
    {
        var member = BuildMemberWithFourFailures();
        Fail(member, Now.AddMinutes(4));
        return member;
    }

    [Fact]
    public void Given_NewMember_When_Reading_Then_HasNoFailuresAndNoLock()
    {
        var member = BuildMember();

        member.FailedLoginCount.Should().Be(0);
        member.FirstFailedLoginAt.Should().BeNull();
        member.LockedUntil.Should().BeNull();
        member.IsLockedOut(Now).Should().BeFalse();
    }

    [Fact]
    public void Given_NoFailure_When_RecordingFirstFailure_Then_CountsOneFromNowAndDoesNotLock()
    {
        var member = BuildMember();

        var locked = Fail(member, Now);

        locked.Should().BeFalse();
        member.FailedLoginCount.Should().Be(1);
        member.FirstFailedLoginAt.Should().Be(Now);
        member.LockedUntil.Should().BeNull();
        member.IsLockedOut(Now).Should().BeFalse();
    }

    [Fact]
    public void Given_ThreeFailures_When_RecordingFourth_Then_ReturnsFalseAndKeepsFirstFailureTime()
    {
        var member = BuildMember();
        Fail(member, Now);
        Fail(member, Now.AddMinutes(1));
        Fail(member, Now.AddMinutes(2));

        var locked = Fail(member, Now.AddMinutes(3));

        locked.Should().BeFalse();
        member.FailedLoginCount.Should().Be(4);
        member.FirstFailedLoginAt.Should().Be(Now);
        member.LockedUntil.Should().BeNull();
    }

    [Fact]
    public void Given_FourFailures_When_RecordingFifthInsideWindow_Then_ReturnsTrueAndLocksForDuration()
    {
        var member = BuildMemberWithFourFailures();
        var fifthAt = Now.AddMinutes(4);

        var locked = Fail(member, fifthAt);

        locked.Should().BeTrue();
        member.LockedUntil.Should().Be(fifthAt.Add(Duration));
        member.FailedLoginCount.Should().Be(0);
        member.FirstFailedLoginAt.Should().BeNull();
        member.IsLockedOut(fifthAt).Should().BeTrue();
    }

    [Fact]
    public void Given_FourFailures_When_FifthComesOneSecondBeforeWindowEnds_Then_Locks()
    {
        var member = BuildMemberWithFourFailures();
        var fifthAt = Now.Add(Window).AddSeconds(-1);

        var locked = Fail(member, fifthAt);

        locked.Should().BeTrue();
        member.LockedUntil.Should().Be(fifthAt.Add(Duration));
    }

    [Fact]
    public void Given_FourFailures_When_FifthComesExactlyWhenWindowOfFirstEnds_Then_StartsNewCount()
    {
        var member = BuildMemberWithFourFailures();
        var fifthAt = Now.Add(Window);

        var locked = Fail(member, fifthAt);

        locked.Should().BeFalse();
        member.FailedLoginCount.Should().Be(1);
        member.FirstFailedLoginAt.Should().Be(fifthAt);
        member.LockedUntil.Should().BeNull();
    }

    [Fact]
    public void Given_FourFailures_When_FifthComesAfterWindow_Then_StartsNewCountFromIt()
    {
        var member = BuildMemberWithFourFailures();
        var fifthAt = Now.AddHours(1);

        var locked = Fail(member, fifthAt);

        locked.Should().BeFalse();
        member.FailedLoginCount.Should().Be(1);
        member.FirstFailedLoginAt.Should().Be(fifthAt);
        member.IsLockedOut(fifthAt).Should().BeFalse();
    }

    [Fact]
    public void Given_WindowCountedFromFirstFailure_When_FailuresKeepComingInsideSlidingWindow_Then_WindowDoesNotMove()
    {
        var member = BuildMember();
        Fail(member, Now);
        Fail(member, Now.AddMinutes(10));
        Fail(member, Now.AddMinutes(14));

        var locked = Fail(member, Now.AddMinutes(16));

        locked.Should().BeFalse();
        member.FailedLoginCount.Should().Be(1);
        member.FirstFailedLoginAt.Should().Be(Now.AddMinutes(16));
    }

    [Fact]
    public void Given_LockedMember_When_RecordingAnotherFailure_Then_ReturnsFalseAndChangesNothing()
    {
        var member = BuildLockedMember();
        var lockedUntil = member.LockedUntil;

        var locked = Fail(member, Now.AddMinutes(5));

        locked.Should().BeFalse();
        member.LockedUntil.Should().Be(lockedUntil);
        member.FailedLoginCount.Should().Be(0);
        member.FirstFailedLoginAt.Should().BeNull();
    }

    [Fact]
    public void Given_LockedMember_When_RecordingFiveMoreFailuresWhileLocked_Then_NeverReturnsTrueAgain()
    {
        var member = BuildLockedMember();
        Fail(member, Now.AddMinutes(5));
        Fail(member, Now.AddMinutes(6));
        Fail(member, Now.AddMinutes(7));
        Fail(member, Now.AddMinutes(8));

        var locked = Fail(member, Now.AddMinutes(9));

        locked.Should().BeFalse();
        member.LockedUntil.Should().Be(Now.AddMinutes(4).Add(Duration));
    }

    [Fact]
    public void Given_LockedMember_When_CheckingOneSecondBeforeLockedUntil_Then_IsLockedOut()
    {
        var member = BuildLockedMember();

        var lockedOut = member.IsLockedOut(member.LockedUntil!.Value.AddSeconds(-1));

        lockedOut.Should().BeTrue();
    }

    [Fact]
    public void Given_LockedMember_When_CheckingExactlyAtLockedUntil_Then_IsNotLockedOut()
    {
        var member = BuildLockedMember();

        var lockedOut = member.IsLockedOut(member.LockedUntil!.Value);

        lockedOut.Should().BeFalse();
    }

    [Fact]
    public void Given_LockOver_When_RecordingFailure_Then_StartsNewCountAndDoesNotLock()
    {
        var member = BuildLockedMember();
        var afterLock = member.LockedUntil!.Value;

        var locked = Fail(member, afterLock);

        locked.Should().BeFalse();
        member.FailedLoginCount.Should().Be(1);
        member.FirstFailedLoginAt.Should().Be(afterLock);
        member.IsLockedOut(afterLock).Should().BeFalse();
    }

    [Fact]
    public void Given_CustomLimits_When_RecordingFailures_Then_UsesThem()
    {
        var member = BuildMember();
        member.RecordFailedLogin(Now, 2, TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(30));

        var locked = member.RecordFailedLogin(Now.AddSeconds(59), 2, TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(30));

        locked.Should().BeTrue();
        member.LockedUntil.Should().Be(Now.AddSeconds(59).AddMinutes(30));
    }

    [Fact]
    public void Given_LimitOfOne_When_RecordingFirstFailure_Then_LocksAtOnce()
    {
        var member = BuildMember();

        var locked = member.RecordFailedLogin(Now, 1, Window, Duration);

        locked.Should().BeTrue();
        member.LockedUntil.Should().Be(Now.Add(Duration));
    }

    [Fact]
    public void Given_ThreeFailures_When_ClearingFailedLogins_Then_CountAndFirstFailureAreReset()
    {
        var member = BuildMember();
        Fail(member, Now);
        Fail(member, Now.AddMinutes(1));
        Fail(member, Now.AddMinutes(2));

        member.ClearFailedLogins();

        member.FailedLoginCount.Should().Be(0);
        member.FirstFailedLoginAt.Should().BeNull();
        member.LockedUntil.Should().BeNull();
    }

    [Fact]
    public void Given_LockedMember_When_ClearingFailedLogins_Then_LockEnds()
    {
        var member = BuildLockedMember();

        member.ClearFailedLogins();

        member.LockedUntil.Should().BeNull();
        member.IsLockedOut(Now.AddMinutes(5)).Should().BeFalse();
    }

    [Fact]
    public void Given_ClearedAfterFourFailures_When_RecordingFailure_Then_CountStartsAgainFromOne()
    {
        var member = BuildMemberWithFourFailures();
        member.ClearFailedLogins();

        var locked = Fail(member, Now.AddMinutes(4));

        locked.Should().BeFalse();
        member.FailedLoginCount.Should().Be(1);
        member.FirstFailedLoginAt.Should().Be(Now.AddMinutes(4));
    }
}
