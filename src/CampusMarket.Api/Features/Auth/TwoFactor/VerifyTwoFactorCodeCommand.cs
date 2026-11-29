using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Features.Auth.Login;

namespace CampusMarket.Api.Features.Auth.TwoFactor;

public sealed record VerifyTwoFactorCodeCommand(Guid ChallengeId, string Code) : ICommand<LoginResponse>;
