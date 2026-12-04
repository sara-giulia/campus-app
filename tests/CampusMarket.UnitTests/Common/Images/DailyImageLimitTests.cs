using CampusMarket.Api.Common.Images;
using Microsoft.Extensions.Options;

namespace CampusMarket.UnitTests.Common.Images;

public class DailyImageLimitTests
{
    private static readonly DateTimeOffset Today = new(2026, 11, 29, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Tomorrow = Today.AddDays(1);

    private static DailyImageLimit BuildLimit(int dailyLimit) =>
        new(Options.Create(new ImageGenerationOptions { DailyLimit = dailyLimit }));

    [Fact]
    public void Given_UtcAfternoon_When_GettingStartOfDay_Then_ReturnsMidnightUtcOfThatDay()
    {
        var now = new DateTimeOffset(2026, 11, 29, 15, 45, 12, TimeSpan.Zero);

        var start = DailyImageLimit.StartOfDay(now);

        start.Should().Be(Today);
        start.Offset.Should().Be(TimeSpan.Zero);
    }

    [Fact]
    public void Given_TimeWithPlusTwoOffsetJustAfterLocalMidnight_When_GettingStartOfDay_Then_ReturnsMidnightUtcOfThePreviousUtcDay()
    {
        var now = new DateTimeOffset(2026, 11, 30, 1, 30, 0, TimeSpan.FromHours(2));

        var start = DailyImageLimit.StartOfDay(now);

        start.Should().Be(new DateTimeOffset(2026, 11, 29, 0, 0, 0, TimeSpan.Zero));
        start.Offset.Should().Be(TimeSpan.Zero);
    }

    [Fact]
    public void Given_NewLimit_When_CheckingNeedsStart_Then_ReturnsTrue()
    {
        var limit = BuildLimit(2);

        var needsStart = limit.NeedsStart(Today);

        needsStart.Should().BeTrue();
    }

    [Fact]
    public void Given_DayStarted_When_CheckingNeedsStartForThatDay_Then_ReturnsFalse()
    {
        var limit = BuildLimit(2);
        limit.StartDay(Today, 0);

        var needsStart = limit.NeedsStart(Today);

        needsStart.Should().BeFalse();
    }

    [Fact]
    public void Given_DayStarted_When_CheckingNeedsStartForAnotherDay_Then_ReturnsTrue()
    {
        var limit = BuildLimit(2);
        limit.StartDay(Today, 0);

        var needsStart = limit.NeedsStart(Tomorrow);

        needsStart.Should().BeTrue();
    }

    [Fact]
    public void Given_DayAlreadyStarted_When_StartingItAgain_Then_KeepsTheFirstCount()
    {
        var limit = BuildLimit(2);
        limit.StartDay(Today, 0);
        limit.StartDay(Today, 2);

        var used = limit.TryUse();

        used.Should().BeTrue();
    }

    [Fact]
    public void Given_LimitThreeAndOneAlreadyMade_When_Using_Then_AllowsTwoMoreCallsThenRefuses()
    {
        var limit = BuildLimit(3);
        limit.StartDay(Today, 1);

        bool[] results = [limit.TryUse(), limit.TryUse(), limit.TryUse()];

        results.Should().Equal(true, true, false);
    }

    [Fact]
    public void Given_AlreadyMadeEqualToLimit_When_Using_Then_ReturnsFalse()
    {
        var limit = BuildLimit(2);
        limit.StartDay(Today, 2);

        var used = limit.TryUse();

        used.Should().BeFalse();
    }

    [Fact]
    public void Given_LimitZero_When_Using_Then_ReturnsFalse()
    {
        var limit = BuildLimit(0);
        limit.StartDay(Today, 0);

        var used = limit.TryUse();

        used.Should().BeFalse();
    }

    [Fact]
    public void Given_LimitReachedYesterday_When_NewDayStarts_Then_CountsFromThatDaysOwnImages()
    {
        var limit = BuildLimit(2);
        limit.StartDay(Today, 2);
        limit.StartDay(Tomorrow, 1);

        bool[] results = [limit.TryUse(), limit.TryUse()];

        results.Should().Equal(true, false);
    }
}
