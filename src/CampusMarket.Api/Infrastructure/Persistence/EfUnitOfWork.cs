using CampusMarket.Api.Common.Events;
using CampusMarket.Api.Domain.AuditLog;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Conversations;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.ModelVersions;
using CampusMarket.Api.Domain.Notifications;
using CampusMarket.Api.Infrastructure.Search;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Npgsql;

namespace CampusMarket.Api.Infrastructure.Persistence;

// After a save that added or changed a listing it also rings ListingIndexSignal, so the listing gets
// (or updates) its vector for the search by meaning.
public sealed class EfUnitOfWork(CampusMarketDbContext db, ILiveEvents liveEvents, ListingIndexSignal listingIndex) : IUnitOfWork
{
    public async Task<int> CommitAsync(CancellationToken ct)
    {
        EnsureAuditEntriesUnchanged();

        // Read what is new before saving (afterwards every entity is Unchanged), and publish only
        // after the save worked, so a member is never told about something that is not in the database.
        var pending = PendingEvents();
        var listingsChanged = db.ChangeTracker.Entries<Listing>()
            .Any(e => e.State is EntityState.Added or EntityState.Modified);

        int saved;
        try
        {
            saved = await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
                                           {
                                               SqlState: PostgresErrorCodes.UniqueViolation,
                                               ConstraintName: RetrainingRun.OneOpenIndexName
                                           })
        {
            // Only the "one open retraining run" index: StartRetrainingHandler can only see two Admins starting at
            // the same moment after the save, and Features cannot depend on EF/Npgsql. The DbUpdateException stays
            // the inner exception. Every other failed save still throws the DbUpdateException unchanged.
            throw new UniqueConstraintException(RetrainingRun.OneOpenIndexName, ex);
        }

        foreach (var (memberId, liveEvent) in pending)
            liveEvents.Publish(memberId, liveEvent);
        if (listingsChanged)
            listingIndex.Notify();

        return saved;
    }

    // One database transaction around every CommitAsync of the work. Live events and the listing index signal
    // of those commits are sent when each one saves (before the transaction commits); the work that uses this
    // (moving the active model version) has neither.
    public async Task ExecuteInTransactionAsync(Func<Task> work, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await work();
        await transaction.CommitAsync(ct);
    }

    // The audit log is append-only: an entry may be Added, never Modified or Deleted. Nothing in the code
    // changes one (no setters, no repository method), so this only catches a future mistake before it is saved.
    private void EnsureAuditEntriesUnchanged()
    {
        if (db.ChangeTracker.Entries<AuditEntry>().Any(e => e.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Audit entries are immutable: they cannot be changed or deleted.");
    }

    // A new notification goes to its member; a new message goes to the other member of its
    // conversation (the conversation is tracked: the handler loaded or created it to add the message).
    // A conversation marked read goes to the member who read it, so the badge in their other tabs
    // updates too. Sending a message also moves the sender's read mark, but that is not a "read".
    private List<(Guid MemberId, LiveEvent Event)> PendingEvents()
    {
        var added = db.ChangeTracker.Entries()
            .Where(e => e.State == EntityState.Added)
            .Select(e => e.Entity)
            .ToList();

        var notifications = added.OfType<Notification>()
            .Select(n => (n.MemberId, LiveEvent.Notification));

        var conversations = db.ChangeTracker.Entries<Conversation>().Select(e => e.Entity);
        var messages = added.OfType<Message>()
            .Join(conversations, m => m.ConversationId, c => c.Id,
                (m, c) => (c.OtherParticipant(m.SenderId), LiveEvent.Message(m.ConversationId)));

        var withNewMessages = added.OfType<Message>().Select(m => m.ConversationId).ToHashSet();
        var reads = db.ChangeTracker.Entries<Conversation>()
            .Where(e => e.State == EntityState.Modified && !withNewMessages.Contains(e.Entity.Id))
            .SelectMany(e => ReadBy(e).Select(memberId => (memberId, LiveEvent.Read(e.Entity.Id))));

        return [.. notifications, .. messages, .. reads];
    }

    private static IEnumerable<Guid> ReadBy(EntityEntry<Conversation> entry)
    {
        if (entry.Property(c => c.BuyerLastReadNumber).IsModified)
            yield return entry.Entity.BuyerId;
        if (entry.Property(c => c.SellerLastReadNumber).IsModified)
            yield return entry.Entity.SellerId;
    }
}
