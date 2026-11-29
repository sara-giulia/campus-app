using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Domain.Common;

namespace CampusMarket.UnitTests.Fakes;

public sealed class FakeGoogleIdTokenVerifier : IGoogleIdTokenVerifier
{
    public Result<GoogleTokenPayload> Result { get; set; } =
        Result<GoogleTokenPayload>.Failure(Error.Validation("Auth.InvalidGoogleToken", "The Google sign-in token is not valid."));

    public int CallCount { get; private set; }

    public string? LastIdToken { get; private set; }

    public void ReturnPayload(string subject, string email, string name) =>
        Result = new GoogleTokenPayload(subject, email, name);

    public void ReturnFailure(Error error) => Result = Result<GoogleTokenPayload>.Failure(error);

    public Task<Result<GoogleTokenPayload>> VerifyAsync(string idToken, CancellationToken ct)
    {
        CallCount++;
        LastIdToken = idToken;
        return Task.FromResult(Result);
    }
}
