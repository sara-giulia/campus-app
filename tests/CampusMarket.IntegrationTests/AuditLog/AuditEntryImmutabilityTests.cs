using CampusMarket.Api.Domain.AuditLog;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Infrastructure.Persistence;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CampusMarket.IntegrationTests.AuditLog;

// EfUnitOfWork.CommitAsync refuses to save a changed or deleted audit entry. No endpoint can do that (the entry
// has no setters and the repository no Update/Delete), so the Act is the CommitAsync of the real unit of work,
// with the entry changed through the DbContext of the same scope. There is no HTTP call in this class.
public sealed class AuditEntryImmutabilityTests : IntegrationTestBase
{
    private const string ImmutableMessage = "Audit entries are immutable: they cannot be changed or deleted.";

    private static readonly Guid SellerId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid AdminId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly DateTimeOffset CreatedAt = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);

    private static AuditEntry NewEntry() =>
        AuditEntry.Create(new AuditEntry.NewAuditEntry(CreatedAt, AdminId, AuditActorRole.Admin, AuditAction.ListingHidden,
            AuditTargetType.Listing, SellerId.ToString(), "reportsConfirmed=0")).Value;

    private static Listing NewListing() =>
        Listing.Create(new Listing.NewListing(SellerId, "Manual POO", Category.Textbook, Condition.Good, 50m, CreatedAt)).Value;

    private Task<List<AuditEntry>> EntriesAsync() =>
        QueryDbAsync(db => db.Set<AuditEntry>().AsNoTracking().ToListAsync());

    [Fact]
    public async Task Given_ModifiedEntry_When_Committing_Then_ThrowsAndSavesNothing()
    {
        // Arrange
        var entry = NewEntry();
        await SeedAsync(entry);
        await using var scope = Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CampusMarketDbContext>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var tracked = await db.Set<AuditEntry>().SingleAsync();
        db.Entry(tracked).Property(e => e.Details).CurrentValue = "reportsConfirmed=99";
        db.Add(NewListing());

        // Act
        var act = () => unitOfWork.CommitAsync(CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage(ImmutableMessage);

        var saved = (await EntriesAsync()).Should().ContainSingle().Subject;
        saved.Details.Should().Be("reportsConfirmed=0");
        (await QueryDbAsync(d => d.Set<Listing>().CountAsync())).Should().Be(0);
    }

    [Fact]
    public async Task Given_DeletedEntry_When_Committing_Then_ThrowsAndTheEntryStays()
    {
        // Arrange
        var entry = NewEntry();
        await SeedAsync(entry);
        await using var scope = Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CampusMarketDbContext>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        db.Remove(await db.Set<AuditEntry>().SingleAsync());

        // Act
        var act = () => unitOfWork.CommitAsync(CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage(ImmutableMessage);

        var saved = (await EntriesAsync()).Should().ContainSingle().Subject;
        saved.Id.Should().Be(entry.Id);
    }

    [Fact]
    public async Task Given_NewEntryAndUnchangedOldEntry_When_Committing_Then_BothAreSaved()
    {
        // Arrange
        var old = NewEntry();
        await SeedAsync(old);
        await using var scope = Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CampusMarketDbContext>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        await db.Set<AuditEntry>().SingleAsync();
        var added = NewEntry();
        db.Add(added);

        // Act
        var saved = await unitOfWork.CommitAsync(CancellationToken.None);

        // Assert
        saved.Should().Be(1);
        (await EntriesAsync()).Select(e => e.Id).Should().BeEquivalentTo([old.Id, added.Id]);
    }
}
