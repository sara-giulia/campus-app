using System.Security.Cryptography;
using System.Text;
using CampusMarket.Api.Domain.Common;

namespace CampusMarket.Api.Domain.Members;

// Short-lived email-code challenge issued after a correct email+password when the
// member has 2FA on. Only the SHA-256 hash of the 6-digit code is stored, so a copy
// of the database cannot be used to complete a login. The factory returns the plain
// code once; the caller mails it immediately and never persists it. The challenge
// expires after Lifetime, accepts at most MaxAttempts wrong codes, and may be used
// only once (ConsumedAt). A resend replaces the hash on the same challenge, so
// the challengeId the client already has keeps working.
public sealed class TwoFactorChallenge
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);
    public const int MaxAttempts = 5;
    public const int CodeLength = 6;
    public static readonly TimeSpan ResendCooldown = TimeSpan.FromSeconds(60);

    // Same answer for an unknown, expired, consumed or too-many-attempts challenge:
    // never leak which of them it was.
    public static readonly Error Expired =
        Error.Validation("Auth.TwoFactorChallengeExpired", "The two-factor code is no longer valid. Request a new one.");

    public static readonly Error InvalidCode =
        Error.Validation("Auth.InvalidTwoFactorCode", "The two-factor code is wrong.");

    public static readonly Error ResendTooSoon =
        Error.Validation("Auth.TwoFactorResendTooSoon", "A new code can be requested only once per minute.");

    public Guid Id { get; private set; }
    public Guid MemberId { get; private set; }
    // Stryker disable once String : the factory always sets CodeHash, so the default value is never observable
    public string CodeHash { get; private set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }
    public DateTimeOffset? ConsumedAt { get; private set; }
    public int Attempts { get; private set; }
    public DateTimeOffset LastSentAt { get; private set; }

    private TwoFactorChallenge() { }

    public static (TwoFactorChallenge Challenge, string PlainCode) Create(Guid memberId, DateTimeOffset now)
    {
        var plain = CreatePlainCode();
        var challenge = new TwoFactorChallenge
        {
            Id = Guid.NewGuid(),
            MemberId = memberId,
            CodeHash = Hash(plain),
            CreatedAt = now,
            ExpiresAt = now.Add(Lifetime),
            Attempts = 0,
            LastSentAt = now,
        };
        return (challenge, plain);
    }

    // Issues a brand-new 6-digit code on this same challenge, resets attempts and
    // the clock. The challengeId stays the same, so the client does not need to
    // learn a new one. Returns ResendTooSoon when a code was issued less than
    // ResendCooldown ago, Expired when the challenge was already consumed.
    public Result<string> Resend(DateTimeOffset now)
    {
        if (ConsumedAt is not null)
            return Result<string>.Failure(Expired);
        if (now - LastSentAt < ResendCooldown)
            return Result<string>.Failure(ResendTooSoon);

        var plain = CreatePlainCode();
        CodeHash = Hash(plain);
        ExpiresAt = now.Add(Lifetime);
        Attempts = 0;
        LastSentAt = now;
        return plain;
    }

    public static string Hash(string code) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(code)));

    public bool IsValid(DateTimeOffset now) =>
        ConsumedAt is null && now < ExpiresAt && Attempts < MaxAttempts;

    // Returns true for a matching code; marks the challenge consumed on the first
    // match so it cannot be used again. Returns false otherwise and counts the
    // attempt; after MaxAttempts the challenge is treated as expired.
    public bool TryConsume(string code, DateTimeOffset now)
    {
        if (!IsValid(now)) return false;

        var incoming = Hash(code);
        // Constant-time comparison of the two SHA-256 hashes (both 64 hex chars).
        var incomingBytes = Encoding.ASCII.GetBytes(incoming);
        var storedBytes = Encoding.ASCII.GetBytes(CodeHash);
        if (incomingBytes.Length != storedBytes.Length ||
            !CryptographicOperations.FixedTimeEquals(incomingBytes, storedBytes))
        {
            Attempts++;
            return false;
        }

        ConsumedAt = now;
        return true;
    }

    // Six-digit code, uniformly sampled with RandomNumberGenerator (not Random),
    // so the codes are not predictable. Always 6 characters, zero-padded.
    private static string CreatePlainCode()
    {
        var value = RandomNumberGenerator.GetInt32(0, 1_000_000);
        return value.ToString("D6", System.Globalization.CultureInfo.InvariantCulture);
    }
}
