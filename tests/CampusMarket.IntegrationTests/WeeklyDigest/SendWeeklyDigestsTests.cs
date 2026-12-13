using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Email;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Favorites;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Domain.Notifications;
using CampusMarket.Api.Domain.Offers;
using CampusMarket.Api.Features.WeeklyDigest.SendWeeklyDigests;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CampusMarket.IntegrationTests.WeeklyDigest;

// The run WeeklyDigestService does, on PostgreSQL, with a clock that stands still at Now and an email sender that records.
public sealed class SendWeeklyDigestsTests : IntegrationTestBase
{
    private const string Subject = "Rezumatul tău săptămânal CampusMarket";
    private const string BaseUrl = "http://localhost:5173";
    private static readonly Guid AdminId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly DateTimeOffset CreatedAt = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Now = new(2026, 11, 20, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset EightDaysAgo = Now.AddDays(-8);

    // The titles of everything the full digest must leave out.
    private static readonly string[] LeftOutTitles =
        ["Calculator Casio", "Carte retele", "Osciloscop", "Halat laborator", "Culegere mate", "Dictionar englez"];

    private readonly ManualTimeProvider _clock = new(Now);
    private readonly RecordingEmailSender _emails = new();

    private readonly Member _ana = Member.Create("Ana Popescu", "ana@student.ro", CreatedAt).Value;
    private readonly Member _ion = Member.Create("Ion Ionescu", "ion@student.ro", CreatedAt).Value;

    // A copy of the API on the same database with the controlled clock and the given email sender.
    private WebApplicationFactory<Program> DigestApi(RecordingEmailSender emails) =>
        Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(_clock);
            services.RemoveAll<IEmailSender>();
            services.AddSingleton<IEmailSender>(emails);
        }));

    private static async Task<Result<int>> RunAsync(WebApplicationFactory<Program> app)
    {
        using var scope = app.Services.CreateScope();
        var handler = scope.ServiceProvider.GetRequiredService<ICommandHandler<SendWeeklyDigestsCommand, int>>();
        return await handler.HandleAsync(new SendWeeklyDigestsCommand(), CancellationToken.None);
    }

    // Ion's listing, Active, at 50 lei.
    private Listing ActiveListing(string title)
    {
        var listing = Listing.Create(new Listing.NewListing(_ion.Id, title, Category.Textbook, Condition.Good, 50m, CreatedAt)).Value;
        listing.Publish(Now.AddDays(30));
        return listing;
    }

    // A favorite saved at 50 lei on a listing whose price went down to 40 lei afterwards.
    private (Listing Listing, Favorite Favorite) ChangedFavoriteOf(Member member, string title = "Manual POO")
    {
        var listing = ActiveListing(title);
        var favorite = Favorite.Create(member.Id, listing, CreatedAt).Value;
        listing.UpdateDetails(new Listing.ListingEdits(title, Category.Textbook, Condition.Good, 40m));
        return (listing, favorite);
    }

    private static Notification MatchFor(Member member, Listing listing, DateTimeOffset createdAt) =>
        Notification.Create(member.Id, NotificationType.SavedSearchMatch,
            $"New listing for your saved search: {listing.Title}", listing.Id, createdAt).Value;

    // Ana's offer, rejected by the seller at the given moment.
    private Offer RejectedOffer(Listing listing, decimal amount, DateTimeOffset rejectedAt)
    {
        var offer = Offer.Make(listing, _ana.Id, amount, rejectedAt.AddDays(-1)).Value;
        offer.Reject(_ion.Id, rejectedAt);
        return offer;
    }

    private Task<Member> SavedMemberAsync(Guid id) =>
        QueryDbAsync(db => db.Set<Member>().AsNoTracking().SingleAsync(m => m.Id == id));

    private Task<Favorite> SavedFavoriteAsync(Guid id) =>
        QueryDbAsync(db => db.Set<Favorite>().AsNoTracking().SingleAsync(f => f.Id == id));

    [Fact]
    public async Task Given_DueMemberWithActivity_When_Running_Then_Returns1AndEmailsOnlyWhatHappenedInThePeriod()
    {
        // Arrange
        _ana.SetWeeklyDigest(true, EightDaysAgo);
        var elena = Member.Create("Elena Radu", "elena@student.ro", CreatedAt).Value;

        var (changed, changedFavorite) = ChangedFavoriteOf(_ana);
        var unchanged = ActiveListing("Calculator Casio");
        var unchangedFavorite = Favorite.Create(_ana.Id, unchanged, CreatedAt).Value;

        var announced = ActiveListing("Notite analiza");
        var announcedBefore = ActiveListing("Carte retele");
        var reserved = ActiveListing("Osciloscop");
        reserved.Reserve(elena.Id, Now.AddDays(-1));

        var lost = ActiveListing("Kit electronica");
        var lostBefore = ActiveListing("Halat laborator");
        var pending = ActiveListing("Culegere mate");
        var withdrawn = ActiveListing("Dictionar englez");
        var withdrawnOffer = Offer.Make(withdrawn, _ana.Id, 30m, Now.AddDays(-3)).Value;
        withdrawnOffer.Withdraw(_ana.Id, Now.AddDays(-2));

        await SeedAsync(
            _ana, _ion, elena,
            changed, unchanged, announced, announcedBefore, reserved, lost, lostBefore, pending, withdrawn,
            changedFavorite, unchangedFavorite,
            MatchFor(_ana, announced, Now.AddDays(-2)),
            MatchFor(_ana, announced, Now.AddDays(-1)),
            MatchFor(_ana, announcedBefore, Now.AddDays(-10)),
            MatchFor(_ana, reserved, Now.AddDays(-2)),
            RejectedOffer(lost, 35m, Now.AddDays(-2)),
            RejectedOffer(lostBefore, 30m, Now.AddDays(-10)),
            Offer.Make(pending, _ana.Id, 30m, Now.AddDays(-1)).Value,
            withdrawnOffer);
        await using var app = DigestApi(_emails);

        // Act
        var result = await RunAsync(app);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(1);

        var email = _emails.Sent.Should().ContainSingle().Subject;
        email.To.Should().Be("ana@student.ro");
        email.Subject.Should().Be(Subject);
        email.Body.Should()
            .Contain($"Manual POO: 50 lei -> 40 lei ({BaseUrl}/listings/{changed.Id})")
            .And.Contain($"Notite analiza: 50 lei ({BaseUrl}/listings/{announced.Id})", Exactly.Once())
            .And.Contain($"Kit electronica: oferta ta de 35 lei nu a fost acceptată ({BaseUrl}/listings/{lost.Id})")
            .And.NotContainAny(LeftOutTitles);
        email.HtmlBody.Should().NotBeNull();
        email.HtmlBody.Should()
            .Contain("Manual POO</a>: <s>50 lei</s> &rarr; <strong>40 lei</strong>")
            .And.Contain("Notite analiza</a>: <strong>50 lei</strong>", Exactly.Once())
            .And.Contain("Kit electronica</a>: oferta ta de 35 lei nu a fost acceptată")
            .And.NotContainAny(LeftOutTitles);

        (await SavedMemberAsync(_ana.Id)).DigestPeriodStart.Should().Be(Now);
        (await SavedFavoriteAsync(changedFavorite.Id)).KnownPrice.Should().Be(40m);
        (await SavedFavoriteAsync(unchangedFavorite.Id)).KnownPrice.Should().Be(50m);
    }

    [Fact]
    public async Task Given_DigestAlreadySentAtThisTime_When_RunningAgain_Then_Returns0AndSendsNoNewEmail()
    {
        // Arrange: the first run sends the digest.
        _ana.SetWeeklyDigest(true, EightDaysAgo);
        var (listing, favorite) = ChangedFavoriteOf(_ana);
        await SeedAsync(_ana, _ion, listing, favorite);
        await using var app = DigestApi(_emails);
        (await RunAsync(app)).Value.Should().Be(1);

        // Act
        var result = await RunAsync(app);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(0);
        _emails.Sent.Should().ContainSingle();
        (await SavedMemberAsync(_ana.Id)).DigestPeriodStart.Should().Be(Now);
        (await SavedFavoriteAsync(favorite.Id)).KnownPrice.Should().Be(40m);
    }

    [Fact]
    public async Task Given_MembersNotDueOffOrSuspended_When_Running_Then_Returns0AndChangesNothing()
    {
        // Arrange: all three saved the same listing at 50 lei, now 40 lei.
        var notDue = Member.Create("Bogdan Pop", "bogdan@student.ro", CreatedAt).Value;
        notDue.SetWeeklyDigest(true, Now.AddDays(-6));
        var off = Member.Create("Cora Dinu", "cora@student.ro", CreatedAt).Value;
        var suspended = Member.Create("Dan Marin", "dan@student.ro", CreatedAt).Value;
        suspended.SetWeeklyDigest(true, EightDaysAgo);
        suspended.Suspend(AdminId, "Spam", null, Now.AddDays(-1));

        var listing = ActiveListing("Manual POO");
        var favorites = new[] { notDue, off, suspended }
            .Select(m => Favorite.Create(m.Id, listing, CreatedAt).Value)
            .ToList();
        listing.UpdateDetails(new Listing.ListingEdits("Manual POO", Category.Textbook, Condition.Good, 40m));
        await SeedAsync([notDue, off, suspended, _ion, listing, .. favorites]);
        await using var app = DigestApi(_emails);

        // Act
        var result = await RunAsync(app);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(0);
        _emails.Attempts.Should().Be(0);
        _emails.Sent.Should().BeEmpty();

        (await SavedMemberAsync(notDue.Id)).DigestPeriodStart.Should().Be(Now.AddDays(-6));
        (await SavedMemberAsync(off.Id)).DigestPeriodStart.Should().BeNull();
        (await SavedMemberAsync(suspended.Id)).DigestPeriodStart.Should().Be(EightDaysAgo);
        var known = await QueryDbAsync(db => db.Set<Favorite>().AsNoTracking().Select(f => f.KnownPrice).ToListAsync());
        known.Should().HaveCount(3).And.OnlyContain(price => price == 50m);
    }

    [Fact]
    public async Task Given_DueMemberWithNothingToTell_When_Running_Then_Returns0AndSendsNothingButStartsTheNextPeriod()
    {
        // Arrange
        _ana.SetWeeklyDigest(true, EightDaysAgo);
        var listing = ActiveListing("Manual POO");
        var favorite = Favorite.Create(_ana.Id, listing, CreatedAt).Value;
        await SeedAsync(_ana, _ion, listing, favorite);
        await using var app = DigestApi(_emails);

        // Act
        var result = await RunAsync(app);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(0);
        _emails.Attempts.Should().Be(0);
        _emails.Sent.Should().BeEmpty();

        (await SavedMemberAsync(_ana.Id)).DigestPeriodStart.Should().Be(Now);
        (await SavedFavoriteAsync(favorite.Id)).KnownPrice.Should().Be(50m);
    }

    [Fact]
    public async Task Given_EmailSenderThrows_When_Running_Then_Returns0AndThePeriodStillMoved()
    {
        // Arrange
        _ana.SetWeeklyDigest(true, EightDaysAgo);
        var (listing, favorite) = ChangedFavoriteOf(_ana);
        await SeedAsync(_ana, _ion, listing, favorite);
        var failing = new RecordingEmailSender { Throws = true };
        await using var app = DigestApi(failing);

        // Act
        var result = await RunAsync(app);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(0);
        failing.Attempts.Should().Be(1);
        failing.Sent.Should().BeEmpty();

        (await SavedMemberAsync(_ana.Id)).DigestPeriodStart.Should().Be(Now);
        (await SavedFavoriteAsync(favorite.Id)).KnownPrice.Should().Be(40m);
    }

    [Fact]
    public async Task Given_FavoriteWithoutKnownPrice_When_Running_Then_DoesNotReportItAndSavesTheCurrentPrice()
    {
        // Arrange: a favorite as it was before the migration filled KnownPrice.
        _ana.SetWeeklyDigest(true, EightDaysAgo);
        var listing = ActiveListing("Manual POO");
        var favorite = Favorite.Create(_ana.Id, listing, CreatedAt).Value;
        await SeedAsync(_ana, _ion, listing, favorite);
        await QueryDbAsync(db => db.Database.ExecuteSqlAsync(
            $"UPDATE \"Favorites\" SET \"KnownPrice\" = NULL WHERE \"Id\" = {favorite.Id}"));
        await using var app = DigestApi(_emails);

        // Act
        var result = await RunAsync(app);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(0);
        _emails.Sent.Should().BeEmpty();

        (await SavedMemberAsync(_ana.Id)).DigestPeriodStart.Should().Be(Now);
        (await SavedFavoriteAsync(favorite.Id)).KnownPrice.Should().Be(50m);
    }

    [Fact]
    public async Task Given_BuyerRejectedTheSellersCounterOffer_When_Running_Then_TheCounterOfferIsNotALostOffer()
    {
        // Arrange: on Manual POO Ana rejected Ion's counter-offer; on Kit electronica Ion rejected Ana's offer.
        _ana.SetWeeklyDigest(true, EightDaysAgo);
        var countered = ActiveListing("Manual POO");
        var offer = Offer.Make(countered, _ana.Id, 30m, Now.AddDays(-3)).Value;
        var counter = offer.Counter(_ion.Id, countered, 45m, Now.AddDays(-2)).Value;
        counter.Reject(_ana.Id, Now.AddDays(-1));
        var lost = ActiveListing("Kit electronica");
        await SeedAsync(_ana, _ion, countered, lost, offer, counter, RejectedOffer(lost, 35m, Now.AddDays(-2)));
        await using var app = DigestApi(_emails);

        // Act
        var result = await RunAsync(app);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(1);

        var email = _emails.Sent.Should().ContainSingle().Subject;
        email.Body.Should().Contain("Kit electronica: oferta ta de 35 lei nu a fost acceptată")
            .And.NotContain("Manual POO");
        email.HtmlBody.Should().Contain("Kit electronica").And.NotContain("Manual POO");

        var saved = await QueryDbAsync(db => db.Set<Offer>().AsNoTracking().SingleAsync(o => o.Id == counter.Id));
        saved.Status.Should().Be(OfferStatus.Rejected);
        saved.ProposedById.Should().Be(_ion.Id);
        (await SavedMemberAsync(_ana.Id)).DigestPeriodStart.Should().Be(Now);
    }
}
