using CampusMarket.Api.Common.Translation;
using CampusMarket.Api.Features.Listings.GetListingTranslation;
using CampusMarket.Api.Infrastructure.Translation;
using CampusMarket.UnitTests.Fakes;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CampusMarket.UnitTests.Features.Listings.GetListingTranslation;

public sealed class TranslationServiceTests : IDisposable
{
    private static readonly DateTimeOffset Now = TranslationTestHost.Now;

    private readonly StubTranslator _translator = new();
    private readonly TranslationTestHost _host;
    private readonly TranslationQueue _queue = new(Options.Create(new TranslationOptions()));
    private readonly ConcurrentFakeLogger<TranslationService> _logger = new();
    private readonly TranslationService _service;

    public TranslationServiceTests()
    {
        _host = new TranslationTestHost(_translator);
        _service = new TranslationService(_host.ScopeFactory, _queue, _logger);
    }

    public void Dispose()
    {
        _service.Dispose();
        _host.Dispose();
        GC.SuppressFinalize(this);
    }

    private bool Logged(LogLevel level, string text) =>
        _logger.Entries.Any(e => e.Level == level && e.Message.Contains(text));

    private async Task StopAsync() => await _service.StopAsync(CancellationToken.None);

    [Fact]
    public async Task Given_QueuedActiveListing_When_ServiceRuns_Then_IsTranslatedAndLogged()
    {
        var listing = _host.Add("Manual de algebra", Now);
        _queue.Enqueue(listing.Id);

        await _service.StartAsync(CancellationToken.None);
        (await TranslationTestHost.WaitUntilAsync(() => _host.Translations.Items.Count == 1)).Should().BeTrue();
        await StopAsync();

        _host.Translations.Items.Single().ListingId.Should().Be(listing.Id);
        _host.Translations.Items.Single().TargetLanguage.Should().Be("en");
        Logged(LogLevel.Information, listing.Id.ToString()).Should().BeTrue();
    }

    [Fact]
    public async Task Given_QueuedDraft_When_ServiceRuns_Then_IsSkippedWithAWarning()
    {
        var draft = _host.Add("Ciorna", Now, publish: false);
        _queue.Enqueue(draft.Id);

        await _service.StartAsync(CancellationToken.None);
        (await TranslationTestHost.WaitUntilAsync(() => Logged(LogLevel.Warning, "Translation.NotActive"))).Should().BeTrue();
        await StopAsync();

        _host.Translations.Items.Should().BeEmpty();
        _translator.CallCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_UnavailableTranslator_When_ServiceRuns_Then_ItIsLoggedAndTheNextIdIsStillProcessed()
    {
        var first = _host.Add("Manual de algebra", Now);
        var second = _host.Add("Notite de analiza", Now.AddMinutes(-1));
        _translator.Failure = call => call == 1 ? new TranslationUnavailableException("down") : null;
        _queue.Enqueue(first.Id);
        _queue.Enqueue(second.Id);

        await _service.StartAsync(CancellationToken.None);
        (await TranslationTestHost.WaitUntilAsync(() => _host.Translations.Items.Count == 1)).Should().BeTrue();
        await StopAsync();

        _host.Translations.Items.Single().ListingId.Should().Be(second.Id);
        Logged(LogLevel.Warning, "Translation.Unavailable").Should().BeTrue();
    }

    [Fact]
    public async Task Given_QuotaFailure_When_ServiceRuns_Then_TheIdsThatFollowAreSkippedWithoutCallingTheTranslator()
    {
        var first = _host.Add("Manual de algebra", Now);
        var second = _host.Add("Notite de analiza", Now.AddMinutes(-1));
        var third = _host.Add("Calculator", Now.AddMinutes(-2));
        _translator.Failure = _ => new TranslationUnavailableException("quota", isQuotaExceeded: true);
        _queue.Enqueue(first.Id);
        _queue.Enqueue(second.Id);
        _queue.Enqueue(third.Id);

        await _service.StartAsync(CancellationToken.None);
        (await TranslationTestHost.WaitUntilAsync(() =>
            _logger.Entries.Count(e => e.Level == LogLevel.Debug && e.Message.Contains("quota")) == 2)).Should().BeTrue();
        await StopAsync();

        _translator.CallCount.Should().Be(1);
        _host.Translations.Items.Should().BeEmpty();
        Logged(LogLevel.Warning, "quota").Should().BeTrue();
    }

    [Fact]
    public async Task Given_TranslatorThrowingAnotherException_When_ServiceRuns_Then_ErrorIsLoggedAndTheLoopGoesOn()
    {
        var first = _host.Add("Manual de algebra", Now);
        var second = _host.Add("Notite de analiza", Now.AddMinutes(-1));
        _translator.Failure = call => call == 1 ? new InvalidOperationException("boom") : null;
        _queue.Enqueue(first.Id);
        _queue.Enqueue(second.Id);

        await _service.StartAsync(CancellationToken.None);
        (await TranslationTestHost.WaitUntilAsync(() => _host.Translations.Items.Count == 1)).Should().BeTrue();
        await StopAsync();

        Logged(LogLevel.Error, first.Id.ToString()).Should().BeTrue();
        _host.Translations.Items.Single().ListingId.Should().Be(second.Id);
    }

    [Fact]
    public async Task Given_RunningService_When_Stopping_Then_TheQueueIsCompletedAndTheServiceEnds()
    {
        await _service.StartAsync(CancellationToken.None);

        await StopAsync();

        _service.ExecuteTask!.IsCompletedSuccessfully.Should().BeTrue();
    }
}
