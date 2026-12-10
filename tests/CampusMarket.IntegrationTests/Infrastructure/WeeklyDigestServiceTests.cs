using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Features.WeeklyDigest.SendWeeklyDigests;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using static CampusMarket.IntegrationTests.Infrastructure.TestHelpers;

namespace CampusMarket.IntegrationTests.Infrastructure;

public sealed class WeeklyDigestServiceTests : IntegrationTestBase
{
    private static readonly string ServiceCategory = typeof(WeeklyDigestService).FullName!;
    private static readonly TimeSpan WaitTimeout = TimeSpan.FromSeconds(5);

    private readonly CapturingLoggerProvider _logs = new();

    // Starts a copy of the API with the digest on, a short interval, the fake handler and the capturing logger.
    private WebApplicationFactory<Program> WithDigest(FakeSendWeeklyDigestsHandler handler) =>
        Factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("WeeklyDigest:Enabled", "true");
            builder.UseSetting("WeeklyDigest:Interval", "00:00:00.100");
            builder.ConfigureLogging(logging => logging.AddProvider(_logs));
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<ICommandHandler<SendWeeklyDigestsCommand, int>>();
                services.AddSingleton<ICommandHandler<SendWeeklyDigestsCommand, int>>(handler);
            });
        });

    private List<CapturingLoggerProvider.Entry> ServiceLogs(LogLevel level) =>
        _logs.Entries.Where(e => e.Category == ServiceCategory && e.Level == level).ToList();

    private async Task DatabaseShouldBeEmptyAsync()
    {
        var members = await QueryDbAsync(db => db.Set<Member>().CountAsync());
        members.Should().Be(0);
    }

    [Fact]
    public async Task Given_DigestEnabled_When_ServiceRuns_Then_CallsHandlerAtStartAndOnTheNextTickAndLogsTheCount()
    {
        // Arrange
        var handler = new FakeSendWeeklyDigestsHandler(FakeSendWeeklyDigestsHandler.Behaviour.ReturnSent);
        await using var app = WithDigest(handler);

        // Act
        app.CreateClient();
        var calledTwice = await WaitUntilAsync(() => handler.Calls >= 2, WaitTimeout);

        // Assert
        calledTwice.Should().BeTrue("the service must run at start and again on the next tick within 5 seconds");
        ServiceLogs(LogLevel.Information).Should().Contain(e =>
            e.Message == $"WeeklyDigestService sent {FakeSendWeeklyDigestsHandler.Sent} digest email(s).");
        ServiceLogs(LogLevel.Error).Should().BeEmpty();

        await DatabaseShouldBeEmptyAsync();
    }

    [Fact]
    public async Task Given_HandlerSendsNothing_When_ServiceRuns_Then_KeepsRunningWithoutLoggingACount()
    {
        // Arrange
        var handler = new FakeSendWeeklyDigestsHandler(FakeSendWeeklyDigestsHandler.Behaviour.ReturnZero);
        await using var app = WithDigest(handler);

        // Act
        app.CreateClient();
        var calledTwice = await WaitUntilAsync(() => handler.Calls >= 2, WaitTimeout);

        // Assert
        calledTwice.Should().BeTrue("the service must call the handler on every tick");
        ServiceLogs(LogLevel.Information).Should().NotContain(e => e.Message.Contains("digest email(s)"));
        ServiceLogs(LogLevel.Error).Should().BeEmpty();

        await DatabaseShouldBeEmptyAsync();
    }

    [Fact]
    public async Task Given_HandlerReturnsFailure_When_ServiceRuns_Then_LogsTheErrorAndKeepsRunning()
    {
        // Arrange
        var handler = new FakeSendWeeklyDigestsHandler(FakeSendWeeklyDigestsHandler.Behaviour.ReturnFailure);
        await using var app = WithDigest(handler);

        // Act
        app.CreateClient();
        var calledTwice = await WaitUntilAsync(() => handler.Calls >= 2, WaitTimeout);

        // Assert
        calledTwice.Should().BeTrue("the service must keep running after a failed run and call the handler again within 5 seconds");
        ServiceLogs(LogLevel.Error).Should().Contain(e =>
            e.Message == "WeeklyDigestService run failed: Test.Failure Digest run failed on purpose.");

        await DatabaseShouldBeEmptyAsync();
    }

    [Fact]
    public async Task Given_HandlerThrows_When_ServiceRuns_Then_LogsTheExceptionAndKeepsRunning()
    {
        // Arrange
        var handler = new FakeSendWeeklyDigestsHandler(FakeSendWeeklyDigestsHandler.Behaviour.Throw);
        await using var app = WithDigest(handler);

        // Act
        app.CreateClient();
        var calledTwice = await WaitUntilAsync(() => handler.Calls >= 2, WaitTimeout);

        // Assert
        calledTwice.Should().BeTrue("the service must keep running after an exception and call the handler again within 5 seconds");
        ServiceLogs(LogLevel.Error).Should().Contain(e =>
            e.Exception is InvalidOperationException && e.Message == "WeeklyDigestService run failed.");

        await DatabaseShouldBeEmptyAsync();
    }

    [Fact]
    public async Task Given_DigestDisabled_When_AppStarts_Then_ServiceIsNotRegistered()
    {
        // Arrange: the test factory sets WeeklyDigest:Enabled to false.

        // Act
        var hostedServices = Factory.Services.GetServices<IHostedService>().ToList();

        // Assert
        hostedServices.Should().NotBeEmpty();
        hostedServices.Should().NotContain(s => s is WeeklyDigestService);

        await DatabaseShouldBeEmptyAsync();
    }
}
