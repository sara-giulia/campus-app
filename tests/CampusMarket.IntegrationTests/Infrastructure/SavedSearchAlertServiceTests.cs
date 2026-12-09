using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Domain.Notifications;
using CampusMarket.Api.Domain.SavedSearches;
using CampusMarket.Api.Features.SavedSearches.CheckSavedSearches;
using CampusMarket.Api.Infrastructure.Background;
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

public sealed class SavedSearchAlertServiceTests : IntegrationTestBase
{
    private const string ServiceCategory = "CampusMarket.Api.Infrastructure.Background.SavedSearchAlertService";
    private static readonly TimeSpan WaitTimeout = TimeSpan.FromSeconds(5);

    private readonly CapturingLoggerProvider _logs = new();

    // Starts a copy of the API with the alerts on, a short interval, the fake handler and the capturing logger.
    private WebApplicationFactory<Program> WithAlerts(FakeCheckSavedSearchesHandler handler) =>
        Factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("SavedSearchAlerts:Enabled", "true");
            builder.UseSetting("SavedSearchAlerts:Interval", "00:00:00.100");
            builder.ConfigureLogging(logging => logging.AddProvider(_logs));
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<ICommandHandler<CheckSavedSearchesCommand, int>>();
                services.AddSingleton<ICommandHandler<CheckSavedSearchesCommand, int>>(handler);
            });
        });

    private List<CapturingLoggerProvider.Entry> ServiceLogs(LogLevel level) =>
        _logs.Entries.Where(e => e.Category == ServiceCategory && e.Level == level).ToList();

    private async Task DatabaseShouldBeEmptyAsync()
    {
        var searches = await QueryDbAsync(db => db.Set<SavedSearch>().CountAsync());
        searches.Should().Be(0);
        var notifications = await QueryDbAsync(db => db.Set<Notification>().CountAsync());
        notifications.Should().Be(0);
    }

    [Fact]
    public async Task Given_AlertsEnabled_When_ServiceRuns_Then_CallsHandlerAtStartAndOnTheNextTickAndLogsTheCount()
    {
        // Arrange
        var handler = new FakeCheckSavedSearchesHandler(FakeCheckSavedSearchesHandler.Behaviour.ReturnNotified);
        await using var app = WithAlerts(handler);

        // Act
        app.CreateClient();
        var calledTwice = await WaitUntilAsync(() => handler.Calls >= 2, WaitTimeout);

        // Assert
        calledTwice.Should().BeTrue("the service must run at start and again on the next tick within 5 seconds");
        ServiceLogs(LogLevel.Information).Should().Contain(e =>
            e.Message == $"SavedSearchAlertService sent {FakeCheckSavedSearchesHandler.Notified} notification(s).");
        ServiceLogs(LogLevel.Error).Should().BeEmpty();

        await DatabaseShouldBeEmptyAsync();
    }

    [Fact]
    public async Task Given_HandlerNotifiesNobody_When_ServiceRuns_Then_KeepsRunningWithoutLoggingACount()
    {
        // Arrange
        var handler = new FakeCheckSavedSearchesHandler(FakeCheckSavedSearchesHandler.Behaviour.ReturnZero);
        await using var app = WithAlerts(handler);

        // Act
        app.CreateClient();
        var calledTwice = await WaitUntilAsync(() => handler.Calls >= 2, WaitTimeout);

        // Assert
        calledTwice.Should().BeTrue("the service must call the handler on every tick");
        ServiceLogs(LogLevel.Information).Should().NotContain(e => e.Message.Contains("notification(s)"));
        ServiceLogs(LogLevel.Error).Should().BeEmpty();

        await DatabaseShouldBeEmptyAsync();
    }

    [Fact]
    public async Task Given_HandlerReturnsFailure_When_ServiceRuns_Then_LogsTheErrorAndKeepsRunning()
    {
        // Arrange
        var handler = new FakeCheckSavedSearchesHandler(FakeCheckSavedSearchesHandler.Behaviour.ReturnFailure);
        await using var app = WithAlerts(handler);

        // Act
        app.CreateClient();
        var calledTwice = await WaitUntilAsync(() => handler.Calls >= 2, WaitTimeout);

        // Assert
        calledTwice.Should().BeTrue("the service must keep running after a failed run and call the handler again within 5 seconds");
        ServiceLogs(LogLevel.Error).Should().Contain(e =>
            e.Message == "SavedSearchAlertService run failed: Test.Failure Run failed on purpose.");

        await DatabaseShouldBeEmptyAsync();
    }

    [Fact]
    public async Task Given_HandlerThrows_When_ServiceRuns_Then_LogsTheExceptionAndKeepsRunning()
    {
        // Arrange
        var handler = new FakeCheckSavedSearchesHandler(FakeCheckSavedSearchesHandler.Behaviour.Throw);
        await using var app = WithAlerts(handler);

        // Act
        app.CreateClient();
        var calledTwice = await WaitUntilAsync(() => handler.Calls >= 2, WaitTimeout);

        // Assert
        calledTwice.Should().BeTrue("the service must keep running after an exception and call the handler again within 5 seconds");
        ServiceLogs(LogLevel.Error).Should().Contain(e =>
            e.Exception is InvalidOperationException && e.Message == "SavedSearchAlertService run failed.");

        await DatabaseShouldBeEmptyAsync();
    }

    [Fact]
    public async Task Given_AlertsDisabled_When_AppStarts_Then_ServiceIsNotRegistered()
    {
        // Arrange: the test factory sets SavedSearchAlerts:Enabled to false.

        // Act
        var hostedServices = Factory.Services.GetServices<IHostedService>().ToList();

        // Assert
        hostedServices.Should().NotBeEmpty();
        hostedServices.Should().NotContain(s => s is SavedSearchAlertService);

        await DatabaseShouldBeEmptyAsync();
    }
}
