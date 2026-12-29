using System.Diagnostics;
using CampusMarket.Api.Common.Translation;
using CampusMarket.Api.Features.Listings.GetListingTranslation;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Translations;
using CampusMarket.Api.Infrastructure.Translation;
using CampusMarket.UnitTests.Fakes;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CampusMarket.UnitTests.Features.Listings.GetListingTranslation;

public class TranslationBackfillServiceTests
{
    private static readonly DateTimeOffset Now = TranslationTestHost.Now;

    private readonly StubTranslator _translator = new();
    private readonly ConcurrentFakeLogger<TranslationBackfillService> _logger = new();

    // Runs the service once and waits until it has finished.
    private async Task RunAsync(TranslationTestHost host, int batchSize = 10, int pauseSeconds = 0)
    {
        var options = Options.Create(new TranslationOptions { BackfillBatchSize = batchSize, BackfillPauseSeconds = pauseSeconds });
        using var service = new TranslationBackfillService(host.ScopeFactory, options, _logger);
        await service.StartAsync(CancellationToken.None);
        await service.ExecuteTask!.WaitAsync(TimeSpan.FromSeconds(20));
        await service.StopAsync(CancellationToken.None);
    }

    private bool Logged(LogLevel level, string text) =>
        _logger.Entries.Any(e => e.Level == level && e.Message.Contains(text));

    [Fact]
    public async Task Given_UnavailableTranslator_When_Running_Then_NothingIsReadOrSaved()
    {
        using var host = new TranslationTestHost(new UnavailableTranslator());
        host.Add("Manual de algebra", Now);

        await RunAsync(host);

        host.Translations.Items.Should().BeEmpty();
        _logger.Entries.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_AnyTranslatorThatIsNotAvailable_When_Running_Then_NothingIsReadOrSavedAndTranslatorNotCalled()
    {
        var translator = new NotAvailableTranslator();
        using var host = new TranslationTestHost(translator);
        host.Add("Manual de algebra", Now);

        await RunAsync(host);

        translator.CallCount.Should().Be(0);
        host.Translations.Items.Should().BeEmpty();
        _logger.Entries.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_EveryActiveListingFresh_When_Running_Then_NothingToDoAndTranslatorNotCalled()
    {
        using var host = new TranslationTestHost(_translator);
        var listing = host.Add("Manual de algebra", Now);
        host.Translations.Items.Add(ListingTranslation.Create(
            listing.Id, "en", "Algebra book", null, "ro", ListingTranslation.HashOf(listing.Title, listing.Description), Now));

        await RunAsync(host);

        _translator.CallCount.Should().Be(0);
        Logged(LogLevel.Information, "already has an English translation").Should().BeTrue();
    }

    [Fact]
    public async Task Given_ListingsInOtherStatuses_When_Running_Then_AreIgnored()
    {
        using var host = new TranslationTestHost(_translator);
        host.Add("Ciorna", Now, publish: false);
        var hidden = host.Add("Ascuns", Now);
        hidden.Hide();
        var sold = host.Add("Vandut", Now);
        sold.Reserve(Guid.NewGuid(), Now);
        sold.ConfirmSale(sold.Reservations.Single().Id, Now);

        await RunAsync(host);

        _translator.CallCount.Should().Be(0);
        host.Translations.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_MissingAndStaleRows_When_Running_Then_TranslatedNewestFirstAndCounted()
    {
        using var host = new TranslationTestHost(_translator);
        var oldest = host.Add("Cel mai vechi", Now.AddDays(-3));
        var stale = host.Add("Vechi dar editat", Now.AddDays(-1));
        var newest = host.Add("Cel mai nou", Now);
        var fresh = host.Add("Deja tradus", Now.AddDays(-2));
        host.Translations.Items.Add(ListingTranslation.Create(
            stale.Id, "en", "Old text", null, "ro", "old-hash", Now));
        host.Translations.Items.Add(ListingTranslation.Create(
            fresh.Id, "en", "Already done", null, "ro", ListingTranslation.HashOf(fresh.Title, fresh.Description), Now));

        await RunAsync(host);

        _translator.Calls.Select(c => c.Title).Should().Equal("Cel mai nou", "Vechi dar editat", "Cel mai vechi");
        host.Translations.Items.Select(t => t.ListingId).Should().BeEquivalentTo([oldest.Id, stale.Id, newest.Id, fresh.Id]);
        host.Translations.Items.Single(t => t.ListingId == stale.Id).SourceHash
            .Should().Be(ListingTranslation.HashOf(stale.Title, stale.Description));
        Logged(LogLevel.Information, "translated 3 of 3").Should().BeTrue();
    }

    [Fact]
    public async Task Given_25PendingListings_When_Running_Then_AllAreTranslatedInBatchesOfTen()
    {
        using var host = new TranslationTestHost(_translator);
        for (var i = 0; i < 25; i++)
            host.Add($"Anunt {i:D2}", Now.AddMinutes(-i));

        await RunAsync(host, batchSize: 10);

        _translator.CallCount.Should().Be(25);
        _translator.Calls.Select(c => c.Title).Should().Equal(Enumerable.Range(0, 25).Select(i => $"Anunt {i:D2}"));
        Logged(LogLevel.Information, "translated 25 of 25").Should().BeTrue();
    }

    [Fact]
    public async Task Given_BatchSizeZero_When_Running_Then_IsTreatedAsOne()
    {
        using var host = new TranslationTestHost(_translator);
        host.Add("Unu", Now);
        host.Add("Doi", Now.AddMinutes(-1));

        await RunAsync(host, batchSize: 0);

        _translator.CallCount.Should().Be(2);
    }

    [Fact]
    public async Task Given_PauseInTheOptions_When_Running_Then_WaitsAfterEveryBatch()
    {
        using var host = new TranslationTestHost(_translator);
        host.Add("Unu", Now);

        var stopwatch = Stopwatch.StartNew();
        await RunAsync(host, batchSize: 1, pauseSeconds: 1);
        stopwatch.Stop();

        stopwatch.Elapsed.Should().BeGreaterThanOrEqualTo(TimeSpan.FromMilliseconds(900));
    }

    [Fact]
    public async Task Given_QuotaFailureOnTheFourthListing_When_Running_Then_StopsAndLogsIt()
    {
        using var host = new TranslationTestHost(_translator);
        for (var i = 0; i < 6; i++)
            host.Add($"Anunt {i}", Now.AddMinutes(-i));
        _translator.Failure = call => call == 4 ? new TranslationUnavailableException("quota", isQuotaExceeded: true) : null;

        await RunAsync(host);

        _translator.CallCount.Should().Be(4);
        host.Translations.Items.Should().HaveCount(3);
        Logged(LogLevel.Information, "translated 3 of 6 listings (stopped early: True)").Should().BeTrue();
    }

    [Fact]
    public async Task Given_OtherUnavailableFailure_When_Running_Then_ThatListingIsSkippedAndTheRunGoesOn()
    {
        using var host = new TranslationTestHost(_translator);
        for (var i = 0; i < 3; i++)
            host.Add($"Anunt {i}", Now.AddMinutes(-i));
        _translator.Failure = call => call == 2 ? new TranslationUnavailableException("503") : null;

        await RunAsync(host);

        _translator.CallCount.Should().Be(3);
        host.Translations.Items.Should().HaveCount(2);
        Logged(LogLevel.Information, "translated 2 of 3 listings (stopped early: False)").Should().BeTrue();
    }

    [Fact]
    public async Task Given_RepositoryThatThrows_When_Running_Then_OnlyLoggedAndTheServiceDoesNotThrow()
    {
        using var host = new TranslationTestHost(_translator, new ThrowingListingRepository());

        await RunAsync(host);

        Logged(LogLevel.Error, "Translation backfill failed").Should().BeTrue();
    }

    // Not an UnavailableTranslator: the backfill reads IsAvailable, not the type of the translator.
    private sealed class NotAvailableTranslator : ITranslator
    {
        public int CallCount { get; private set; }

        public bool IsAvailable => false;

        public Task<TranslatedText> TranslateAsync(
            string title, string? description, string targetLanguage, CancellationToken ct = default)
        {
            CallCount++;
            return Task.FromResult(new TranslatedText(title, description, "RO"));
        }
    }

    private sealed class ThrowingListingRepository : IListingRepository
    {
        public Task<bool> AddAsync(Listing listing, CancellationToken ct = default) => throw new InvalidOperationException("db down");
        public Task<Listing?> GetByIdAsync(Guid id, CancellationToken ct = default) => throw new InvalidOperationException("db down");
        public Task<IReadOnlyList<Listing>> GetAllAsync(CancellationToken ct = default) => throw new InvalidOperationException("db down");
        public Task<(IReadOnlyList<Listing> Items, int TotalCount)> SearchAsync(ListingSearchFilter filter, ListingSort sort, DateTimeOffset now, int page, int pageSize, CancellationToken ct = default) => throw new InvalidOperationException("db down");
        public Task<IReadOnlyList<Listing>> GetSearchCandidatesAsync(ListingSearchFilter filter, CancellationToken ct = default) => throw new InvalidOperationException("db down");
        public void Update(Listing listing) => throw new InvalidOperationException("db down");
        public void Delete(Listing listing) => throw new InvalidOperationException("db down");
        public Task<IReadOnlyList<Listing>> GetByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct = default) => throw new InvalidOperationException("db down");
        public Task<IReadOnlyList<Listing>> GetActiveBySellerAsync(Guid sellerId, CancellationToken ct = default) => throw new InvalidOperationException("db down");
        public Task<int> CountActiveReservationsAsync(Guid memberId, CancellationToken ct = default) => throw new InvalidOperationException("db down");
    }
}
