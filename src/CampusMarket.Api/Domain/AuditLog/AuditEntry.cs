using CampusMarket.Api.Domain.Common;

namespace CampusMarket.Api.Domain.AuditLog;

// One line of the audit log: who did what, on what, when. Written by the handler of the action, in the
// same CommitAsync as the change itself, so there is never an action without its entry or the opposite.
// Immutable: private constructor, private setters, no method changes it, and IAuditLogRepository has no
// Update or Delete. There is no foreign key to Members/Listings/...: an entry outlives its actor and target.
// Details is a short text for people (never a password, code, token, email or card data).
public sealed class AuditEntry
{
    public const int MaxTargetIdLength = 64;
    public const int MaxDetailsLength = 1000;

    public Guid Id { get; private set; }
    public DateTimeOffset OccurredAt { get; private set; }
    // Null only for ActorRole.System.
    public Guid? ActorId { get; private set; }
    public AuditActorRole ActorRole { get; private set; }
    public AuditAction Action { get; private set; }
    public AuditTargetType TargetType { get; private set; }
    // A string, not a Guid: a category is identified by its key ("Textbook"), everything else by Guid.ToString().
    // Stryker disable once String : Create always sets TargetId, so the default value is never observable
    public string TargetId { get; private set; } = string.Empty;
    public string? Details { get; private set; }

    private AuditEntry() { }

    /// <summary>
    /// Creates an entry. <paramref name="details"/> is trimmed, blank becomes null and a longer text is
    /// cut to <see cref="MaxDetailsLength"/> characters (an entry is never refused because of its details).
    /// </summary>
    // What one audit line records: when the action happened, who did it (ActorId is null for the System
    // role, otherwise the member's id), the action, and which entity (TargetType + TargetId) it changed.
    // Details is an optional short text for people; it is trimmed and cut to MaxDetailsLength.
    public sealed record NewAuditEntry(
        DateTimeOffset OccurredAt,
        Guid? ActorId,
        AuditActorRole ActorRole,
        AuditAction Action,
        AuditTargetType TargetType,
        string? TargetId,
        string? Details = null);

    public static Result<AuditEntry> Create(NewAuditEntry input)
    {
        var (occurredAt, actorId, actorRole, action, targetType, targetId, details) = input;
        if (!Enum.IsDefined(actorRole))
            return Result<AuditEntry>.Failure(
                Error.Validation("AuditEntry.ActorRoleInvalid", "The actor role is not valid."));
        if (!Enum.IsDefined(action))
            return Result<AuditEntry>.Failure(
                Error.Validation("AuditEntry.ActionInvalid", "The action is not valid."));
        if (!Enum.IsDefined(targetType))
            return Result<AuditEntry>.Failure(
                Error.Validation("AuditEntry.TargetTypeInvalid", "The target type is not valid."));

        if (actorRole == AuditActorRole.System && actorId is not null)
            return Result<AuditEntry>.Failure(
                Error.Validation("AuditEntry.SystemWithActor", "A System entry must not have an actor id."));
        if (actorRole != AuditActorRole.System && (actorId is null || actorId.Value == Guid.Empty))
            return Result<AuditEntry>.Failure(
                Error.Validation("AuditEntry.ActorEmpty", "The actor id must not be empty."));

        if (string.IsNullOrWhiteSpace(targetId))
            return Result<AuditEntry>.Failure(
                Error.Validation("AuditEntry.TargetEmpty", "The target id must not be empty."));
        if (targetId.Trim().Length > MaxTargetIdLength)
            return Result<AuditEntry>.Failure(
                Error.Validation("AuditEntry.TargetTooLong", $"The target id must have at most {MaxTargetIdLength} characters."));

        return new AuditEntry
        {
            Id = Guid.NewGuid(),
            OccurredAt = occurredAt.ToUniversalTime(),
            ActorId = actorId,
            ActorRole = actorRole,
            Action = action,
            TargetType = targetType,
            TargetId = targetId.Trim(),
            Details = Shorten(details, MaxDetailsLength)
        };
    }

    /// <summary>
    /// Trims <paramref name="text"/> and cuts it to <paramref name="maxLength"/> characters; null or blank
    /// gives null. Used for Details and, by the handlers, for free text put inside Details (the suspension reason).
    /// </summary>
    public static string? Shorten(string? text, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;

        var trimmed = text.Trim();
        // Stryker disable once Equality : at exactly maxLength, trimmed[..maxLength] is the same string, so < and <= give the same result
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }
}
