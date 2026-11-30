using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Features.Auth.Login;

namespace CampusMarket.Api.Features.Auth.GoogleSignIn;

// Reuses LoginResponse so the frontend "Continue with Google" button can share the token
// handling with the password login path (both 2FA-challenge and the tokens shape).
public sealed record GoogleSignInCommand(string IdToken) : ICommand<LoginResponse>;
