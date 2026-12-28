using CampusMarket.Api.Domain.Common;

namespace CampusMarket.Api.Domain.Members;

public sealed record Email
{
    public string Value { get; }

    private Email(string value)
    {
        Value = value;
    }

    public static Result<Email> Create(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return Result<Email>.Failure(Error.Validation("Email.Empty", "Email must not be empty."));

        var normalized = value.Trim().ToLowerInvariant();
        var atIndex = normalized.IndexOf('@');

        if (atIndex <= 0 || atIndex == normalized.Length - 1 || normalized.LastIndexOf('@') != atIndex)
            return Result<Email>.Failure(Error.Validation("Email.Invalid", "Email must contain one @ with text before and after it."));

        return new Email(normalized);
    }

    // The domain that stamps a Student-verified badge on the member. One domain for now (the
    // Information Faculty of the Alexandru Ioan Cuza University in Iași); add more here if the list grows.
    // Matched exactly, with the `@`, so a `@info.uaic.ro.other.com` or `info.uaic.ro` plain string is not accepted.
    public const string StudentDomainSuffix = "@info.uaic.ro";

    // True when this email is from a recognized university domain. Set at registration (and when the
    // profile email is updated) to flip Member.IsStudentVerified on or off.
    public bool IsFromStudentDomain =>
        Value.EndsWith(StudentDomainSuffix, StringComparison.Ordinal);
}