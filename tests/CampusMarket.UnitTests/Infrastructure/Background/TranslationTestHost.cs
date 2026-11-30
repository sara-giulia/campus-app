using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Translation;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Domain.Translations;
using CampusMarket.Api.Features.Listings.GetListingTranslation;
using CampusMarket.UnitTests.Fakes;
using Microsoft.Extensions.DependencyInjection;

namespace CampusMarket.UnitTests.Infrastructure.Background;

// The services the two translation background services need, with the in-memory fakes: the real handler,
// a seller saved as a real Member, and the translator the test gives.
public sealed class TranslationTestHost : IDisposable
{
    public static readonly DateTimeOffset Now = new(2026, 11, 29, 10, 0, 0, TimeSpan.Zero);

    public FakeListingRepository Listings { get; } = new();
    public FakeMemberRepository Members { get; } = new();
    public FakeListingTranslationRepository Translations { get; } = new();
    public Member Seller { get; } = Member.Create("Ion Ionescu", "ion@campus.ro", Now).Value;
    public ServiceProvider Provider { get; }

    public TranslationTestHost(ITranslator translator, IListingRepository? listings = null)
    {
        Members.Items[Seller.Id] = Seller;
        var services = new ServiceCollection();
        services.AddSingleton<IListingRepository>(listings ?? Listings);
        services.AddSingleton<IMemberRepository>(Members);
        services.AddSingleton<IListingTranslationRepository>(Translations);
        services.AddSingleton(translator);
        services.AddSingleton<TimeProvider>(new FixedTimeProvider(Now));
        services.AddTransient<IQueryHandler<GetListingTranslationQuery, GetListingTranslationResponse>, GetListingTranslationHandler>();
        Provider = services.BuildServiceProvider();
    }

    public IServiceScopeFactory ScopeFactory => Provider.GetRequiredService<IServiceScopeFactory>();

    public Listing Add(string title, DateTimeOffset createdAt, bool publish = true, string? description = "Stare buna")
    {
        var listing = Listing.Create(Seller.Id, title, Category.Textbook, Condition.Good, 30m, createdAt, description).Value;
        if (publish)
            listing.Publish(Now.AddDays(30));
        Listings.Items[listing.Id] = listing;
        return listing;
    }

    public void Dispose() => Provider.Dispose();

    // Polls until the condition holds or the time runs out, so a bug cannot hang the run.
    public static async Task<bool> WaitUntilAsync(Func<bool> condition, int timeoutMs = 5000)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (DateTime.UtcNow < deadline)
        {
            if (condition())
                return true;
            await Task.Delay(20);
        }

        return condition();
    }
}
