using CampusMarket.Api.Domain.Common;

namespace CampusMarket.Api.Domain.Listings;

public sealed class Listing
{
    public const int MaxTitleLength = 100;
    public const int MaxDescriptionLength = 1000;

    private readonly List<Reservation> _reservations = new();
    public IReadOnlyList<Reservation> Reservations => _reservations.AsReadOnly();

    public Guid Id { get; private set; }
    public Guid SellerId { get; private set; }
    // Stryker disable once String : the factory always sets Title, so the default value is never observable
    public string Title { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    // Category, Condition and Price may be missing only while the listing is a draft: a draft needs just a
    // title. Publish refuses a draft without them and UpdateDetails refuses to clear them on a listing that is
    // not a draft, so every listing that is not a Draft has all three (IsComplete is true).
    public Category? Category { get; private set; }
    public Condition? Condition { get; private set; }
    public Money? Price { get; private set; }
    public ListingStatus Status { get; private set; }
    public int Version { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    // Set when the listing is published or renewed; null for a draft that was never published.
    public DateTimeOffset? ExpiresAt { get; private set; }
    // Optional: the public campus pickup point the seller chose for the handoff.
    // Null when the seller picked a custom location or did not pick one.
    public Guid? PickupPointId { get; private set; }
    // Optional: a custom handoff location the seller chose when no admin-managed pickup point
    // fits. Mutually exclusive with PickupPointId; a listing never has both.
    public CustomPickup? CustomPickup { get; private set; }
    // Set when the seller pays for a paid promotion (Stripe Checkout). The listing is shown first
    // in the search until this moment, then it falls back to its normal order. Null when the listing
    // has never been promoted, or when the previous promotion has already been consumed.
    public DateTimeOffset? PromotedUntil { get; private set; }

    private Listing() { }

    // The inputs that make a new draft listing. Title and the four classification fields (category, condition,
    // price, description) may be left null on a draft and are only required when the listing is published.
    // PickupPointId and CustomPickup are mutually exclusive.
    public sealed record NewListing(
        Guid SellerId,
        string Title,
        Category? Category,
        Condition? Condition,
        decimal? Price,
        DateTimeOffset CreatedAt,
        string? Description = null,
        Guid? PickupPointId = null,
        CustomPickup? CustomPickup = null);

    // The inputs UpdateDetails writes back on a listing: the same classification fields as NewListing without
    // SellerId or CreatedAt (both are set at creation time and never change).
    public sealed record ListingEdits(
        string Title,
        Category? Category,
        Condition? Condition,
        decimal? Price,
        string? Description = null,
        Guid? PickupPointId = null,
        CustomPickup? CustomPickup = null);

    public static Result<Listing> Create(NewListing input)
    {
        if (input.SellerId == Guid.Empty)
            return Result<Listing>.Failure(
                Error.Validation("Listing.SellerEmpty", "Seller id must not be empty."));

        if (input.PickupPointId.HasValue && input.CustomPickup is not null)
            return Result<Listing>.Failure(
                Error.Validation("Listing.PickupAmbiguous", "A listing cannot have both a pickup point and a custom pickup."));

        var details = ValidateDetails(input.Title, input.Description, input.Category, input.Condition, input.Price);
        if (details.IsFailure)
            return Result<Listing>.Failure(details.Error);

        return new Listing
        {
            Id = Guid.NewGuid(),
            SellerId = input.SellerId,
            Title = input.Title.Trim(),
            Description = NormalizeDescription(input.Description),
            Category = input.Category,
            Condition = input.Condition,
            Price = details.Value,
            Status = ListingStatus.Draft,
            Version = 1,
            CreatedAt = input.CreatedAt,
            PickupPointId = input.PickupPointId,
            CustomPickup = input.CustomPickup
        };
    }

    public Result<Listing> UpdateDetails(ListingEdits edits)
    {
        if (Status == ListingStatus.Sold)
            return Result<Listing>.Failure(
                Error.Validation("Listing.Sold", "A sold listing cannot be changed."));

        if (edits.PickupPointId.HasValue && edits.CustomPickup is not null)
            return Result<Listing>.Failure(
                Error.Validation("Listing.PickupAmbiguous", "A listing cannot have both a pickup point and a custom pickup."));

        var details = ValidateDetails(edits.Title, edits.Description, edits.Category, edits.Condition, edits.Price);
        if (details.IsFailure)
            return Result<Listing>.Failure(details.Error);

        // A published (or reserved, sold, expired, hidden) listing keeps all its details: only a draft may lack them.
        if (Status != ListingStatus.Draft)
        {
            var missing = RequireComplete(edits.Category, edits.Condition, details.Value);
            if (missing is not null)
                return Result<Listing>.Failure(missing);
        }

        Title = edits.Title.Trim();
        Description = NormalizeDescription(edits.Description);
        Category = edits.Category;
        Condition = edits.Condition;
        Price = details.Value;
        PickupPointId = edits.PickupPointId;
        CustomPickup = edits.CustomPickup;
        Version++;

        return this;
    }

    // expiresAt is computed by the caller (now + Listings:ExpiryDays).
    public Result<Listing> Publish(DateTimeOffset expiresAt)
    {
        if (Status != ListingStatus.Draft)
            return Result<Listing>.Failure(
                Error.Validation("Listing.NotDraft", "Only a draft listing can be published."));

        var missing = RequireComplete(Category, Condition, Price);
        if (missing is not null)
            return Result<Listing>.Failure(missing);

        Status = ListingStatus.Active;
        ExpiresAt = expiresAt;
        Version++;

        return this;
    }

    // Only an Active listing expires (Reserved, Sold, Draft and Hidden do not). Called by the background
    // job (Features/Listings/ExpireListings). Returns false when nothing changed.
    public bool Expire(DateTimeOffset currentTime)
    {
        // A listing without ExpiresAt never expires (treated as expiring at the end of time).
        if (Status != ListingStatus.Active || ExpiresAt.GetValueOrDefault(DateTimeOffset.MaxValue) > currentTime)
            return false;

        Status = ListingStatus.Expired;
        Version++;

        return true;
    }

    // Called after a successful Stripe payment: the listing is shown first in the search until
    // promotedUntil. Only an Active listing can be promoted (a draft, expired, sold, reserved or
    // hidden one makes no sense); the caller may extend an existing promotion by passing the new
    // end-date, which replaces the current one. The caller computes promotedUntil (now + the paid days).
    public Result<Listing> Promote(DateTimeOffset promotedUntil)
    {
        if (Status != ListingStatus.Active)
            return Result<Listing>.Failure(
                Error.Validation("Listing.NotActive", "Only an active listing can be promoted."));

        PromotedUntil = promotedUntil;
        Version++;

        return this;
    }

    // True while the promotion is still running. The search uses it to order listings
    // and the response to show the "Promovat" label.
    public bool IsPromotedAt(DateTimeOffset currentTime) =>
        PromotedUntil is { } until && until > currentTime;

    // The seller puts an expired listing back in the search for another period.
    public Result<Listing> Renew(DateTimeOffset expiresAt)
    {
        if (Status != ListingStatus.Expired)
            return Result<Listing>.Failure(
                Error.Validation("Listing.NotExpired", "Only an expired listing can be renewed."));

        Status = ListingStatus.Active;
        ExpiresAt = expiresAt;
        Version++;

        return this;
    }

    // agreedPrice: set when the reservation comes from an accepted offer (Domain/Offers), otherwise the
    // buyer pays the listing's price.
    public Result<Reservation> Reserve(Guid buyerId, DateTimeOffset currentTime, Money? agreedPrice = null)
    {
        if (Status != ListingStatus.Active)
            return Result<Reservation>.Failure(
                Error.Validation("Listing.NotActive", "Only an active listing can be reserved."));
        if (buyerId == Guid.Empty)
            return Result<Reservation>.Failure(
                Error.Validation("Reservation.InvalidBuyer", "Buyer id must not be empty."));
        if (buyerId == SellerId)
            return Result<Reservation>.Failure(
                Error.Validation("Reservation.OwnListing", "A seller cannot reserve their own listing."));

        var reservation = Reservation.Create(Id, buyerId, currentTime, agreedPrice?.Amount);
        _reservations.Add(reservation);
        Status = ListingStatus.Reserved;
        Version++;

        return reservation;
    }

    public Result<Listing> ConfirmSale(Guid reservationId, DateTimeOffset currentTime)
    {
        var reservation = _reservations.FirstOrDefault(r => r.Id == reservationId);
        if (reservation is null)
            return Result<Listing>.Failure(
                Error.NotFound("Reservation.NotFound", "Reservation not found."));
        
        if (reservation.IsExpired(currentTime))
            return Result<Listing>.Failure(
                Error.Validation("Reservation.Expired", "The reservation has expired."));

        // A listing has at most one active reservation (Reserve needs an Active listing and sets it to Reserved),
        // so there are no other active reservations to cancel here.
        var completed = reservation.Complete();
        if (completed.IsFailure)
            return Result<Listing>.Failure(completed.Error);

        Status = ListingStatus.Sold;
        Version++;

        return this;
    }

    // A listing has at most one active reservation (Reserve needs an Active listing and sets it to Reserved).
    // Returns the number of reservations that were expired (0 or 1).
    public int ExpireReservations(DateTimeOffset currentTime)
    {
        var active = _reservations.FirstOrDefault(r => r.Status == ReservationStatus.Active);
        if (active is null || !active.IsExpired(currentTime))
            return 0;

        active.Expire();
        Status = ListingStatus.Active;
        Version++;

        return 1;
    }

    public Result<Listing> CancelReservation(Guid reservationId)
    {
        var reservation = _reservations.FirstOrDefault(r => r.Id == reservationId);
        if (reservation is null)
            return Result<Listing>.Failure(
                Error.NotFound("Reservation.NotFound", "Reservation not found."));

        // Reservation.Cancel already refuses a reservation that is not active.
        // An active reservation always means the listing is Reserved, so no extra check is needed.
        var cancelResult = reservation.Cancel();
        if (cancelResult.IsFailure)
            return Result<Listing>.Failure(cancelResult.Error);

        Status = ListingStatus.Active;
        Version++;

        return this;
    }

    // Only an Admin hides a listing (Features/Moderation/HideListing). A hidden listing is not in the search,
    // cannot be reserved, reported or added to favorites. A reserved listing loses its active reservation.
    public Result<Listing> Hide()
    {
        if (Status == ListingStatus.Hidden)
            return Result<Listing>.Failure(
                Error.Validation("Listing.AlreadyHidden", "The listing is already hidden."));
        if (Status is not (ListingStatus.Active or ListingStatus.Reserved))
            return Result<Listing>.Failure(
                Error.Validation("Listing.CannotHide", "Only an active or reserved listing can be hidden."));

        // A Reserved listing has exactly one active reservation (see Reserve).
        _reservations.FirstOrDefault(r => r.Status == ReservationStatus.Active)?.Cancel();

        Status = ListingStatus.Hidden;
        Version++;

        return this;
    }

    // Checks the details shared by Create and UpdateDetails. Category, condition and price are optional here
    // (a draft may lack them), but when one is sent it must be valid.
    // On success it returns the validated price (null when none was sent), so the caller does not create Money twice.
    private static Result<Money?> ValidateDetails(string? title, string? description, Category? category, Condition? condition, decimal? price)
    {
        if (category is { } c && !Enum.IsDefined(c))
            return Result<Money?>.Failure(
                Error.Validation("Listing.CategoryInvalid", "Unknown category."));
        if (condition is { } k && !Enum.IsDefined(k))
            return Result<Money?>.Failure(
                Error.Validation("Listing.ConditionInvalid", "Unknown condition."));

        var textError = ValidateText(title, description);
        if (textError is not null)
            return Result<Money?>.Failure(textError);

        if (price is not { } amount)
            return Result<Money?>.Success(null);

        var money = Money.Create(amount);
        return money.IsFailure ? Result<Money?>.Failure(money.Error) : Result<Money?>.Success(money.Value);
    }

    // What publishing needs besides the title: category, condition and price. Returns the error of the first
    // missing one (category, then condition, then price), or null when the listing is complete.
    private static Error? RequireComplete(Category? category, Condition? condition, Money? price)
    {
        if (category is null)
            return Error.Validation("Listing.CategoryRequired", "Category is required to publish the listing.");
        if (condition is null)
            return Error.Validation("Listing.ConditionRequired", "Condition is required to publish the listing.");
        if (price is null)
            return Error.Validation("Listing.PriceRequired", "Price is required to publish the listing.");
        return null;
    }

    // True when the listing has everything publishing needs. Always true for a listing that is not a Draft.
    public bool IsComplete => Category is not null && Condition is not null && Price is not null;

    // Category and condition must be sent (the request fields are nullable so that a missing one is an
    // error, not the first enum value). Used by create, update and the price suggestion.
    public static Result<(Category Category, Condition Condition)> RequireClassification(Category? category, Condition? condition)
    {
        if (category is null)
            return Result<(Category, Condition)>.Failure(
                Error.Validation("Listing.CategoryRequired", "Category is required."));
        if (condition is null)
            return Result<(Category, Condition)>.Failure(
                Error.Validation("Listing.ConditionRequired", "Condition is required."));

        return (category.Value, condition.Value);
    }

    // A draft and a listing hidden by a moderator are private: only the seller or an Admin sees them.
    // Everyone else gets "not found", the same answer as for a listing that does not exist.
    public bool IsVisibleTo(Guid? requesterId, bool isAdmin) =>
        Status is not (ListingStatus.Draft or ListingStatus.Hidden) || isAdmin || requesterId == SellerId;

    // The title and description rules, in one place. The suggestion endpoints (price, category)
    // use them too, so a caller gets the same errors there as when creating a listing.
    // Returns null when both are valid.
    public static Error? ValidateText(string? title, string? description)
    {
        if (description is not null && description.Trim().Length > MaxDescriptionLength)
            return Error.Validation("Listing.DescriptionTooLong", $"Description must have at most {MaxDescriptionLength} characters.");

        if (string.IsNullOrWhiteSpace(title))
            return Error.Validation("Listing.TitleEmpty", "Title must not be empty.");
        if (title.Trim().Length > MaxTitleLength)
            return Error.Validation("Listing.TitleTooLong", $"Title must have at most {MaxTitleLength} characters.");

        return null;
    }
    
    // An empty or blank description is stored as null, so "no description" has only one form.
    private static string? NormalizeDescription(string? description) =>
        string.IsNullOrWhiteSpace(description) ? null : description.Trim();
}

