using CampusMarket.Api.Domain.AuditLog;
using CampusMarket.Api.Domain.Blocks;
using CampusMarket.Api.Domain.Categories;
using CampusMarket.Api.Domain.Conversations;
using CampusMarket.Api.Domain.Favorites;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Domain.ModelVersions;
using CampusMarket.Api.Domain.Photos;
using CampusMarket.Api.Domain.PickupPoints;
using CampusMarket.Api.Domain.Notifications;
using CampusMarket.Api.Domain.Offers;
using CampusMarket.Api.Domain.Payments;
using CampusMarket.Api.Domain.Push;
using CampusMarket.Api.Domain.Reports;
using CampusMarket.Api.Domain.Reviews;
using CampusMarket.Api.Domain.SavedSearches;
using CampusMarket.Api.Domain.TrainingExamples;
using CampusMarket.Api.Domain.Views;
using CampusMarket.Api.Domain.Translations;
using CampusMarket.Api.Infrastructure.Search;
using Microsoft.EntityFrameworkCore;

namespace CampusMarket.Api.Infrastructure.Persistence;

public sealed class CampusMarketDbContext : DbContext
{
    public CampusMarketDbContext(DbContextOptions<CampusMarketDbContext> options) : base(options)
    {
    }

    public DbSet<Listing> Listings => Set<Listing>();
    public DbSet<Member> Members => Set<Member>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Favorite> Favorites => Set<Favorite>();
    public DbSet<Report> Reports => Set<Report>();
    public DbSet<MemberReport> MemberReports => Set<MemberReport>();
    public DbSet<Review> Reviews => Set<Review>();
    public DbSet<SaleRecord> SaleRecords => Set<SaleRecord>();
    public DbSet<Conversation> Conversations => Set<Conversation>();
    public DbSet<PasswordResetToken> PasswordResetTokens => Set<PasswordResetToken>();
    public DbSet<TwoFactorChallenge> TwoFactorChallenges => Set<TwoFactorChallenge>();
    public DbSet<Photo> Photos => Set<Photo>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<ListingCategory> Categories => Set<ListingCategory>();
    public DbSet<PickupPoint> PickupPoints => Set<PickupPoint>();
    public DbSet<Offer> Offers => Set<Offer>();
    public DbSet<MemberBlock> MemberBlocks => Set<MemberBlock>();
    public DbSet<ListingView> ListingViews => Set<ListingView>();
    public DbSet<ListingEmbedding> ListingEmbeddings => Set<ListingEmbedding>();
    public DbSet<ListingPhotoEmbedding> ListingPhotoEmbeddings => Set<ListingPhotoEmbedding>();
    public DbSet<ListingTitleEmbedding> ListingTitleEmbeddings => Set<ListingTitleEmbedding>();
    public DbSet<TrainingExample> TrainingExamples => Set<TrainingExample>();
    public DbSet<ListingTranslation> ListingTranslations => Set<ListingTranslation>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();
    public DbSet<ModelVersion> ModelVersions => Set<ModelVersion>();
    public DbSet<ModelArtifact> ModelArtifacts => Set<ModelArtifact>();
    public DbSet<RetrainingRun> RetrainingRuns => Set<RetrainingRun>();
    public DbSet<PushSubscription> PushSubscriptions => Set<PushSubscription>();
    public DbSet<SavedSearch> SavedSearches => Set<SavedSearch>();
    public DbSet<SavedSearchMatch> SavedSearchMatches => Set<SavedSearchMatch>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // pgvector, for the vectors of the search by meaning (ListingEmbeddings).
        modelBuilder.HasPostgresExtension("vector");
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CampusMarketDbContext).Assembly);
    }
}
