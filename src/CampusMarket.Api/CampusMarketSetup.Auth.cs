using System.Text;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Infrastructure.Auth;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace CampusMarket.Api;

// Authentication and authorization: the password hasher, JWT signing and validation,
// the Google "Continue with Google" ID-token verifier, the suspension short-circuit
// on every authenticated request, and the Admin policy that the admin endpoints
// require.
public static partial class CampusMarketSetup
{
    internal static IServiceCollection AddCampusMarketAuth(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<IPasswordHasher, AspNetPasswordHasher>();
        services.AddOptions<JwtOptions>().BindConfiguration("Jwt");
        services.AddOptions<LockoutOptions>()
            .Bind(configuration.GetSection(LockoutOptions.SectionName))
            .Validate(o => o.MaxFailedAttempts >= 1, "Auth:Lockout:MaxFailedAttempts must be at least 1.")
            .Validate(o => o.FailureWindow > TimeSpan.Zero, "Auth:Lockout:FailureWindow must be positive.")
            .Validate(o => o.LockoutDuration > TimeSpan.Zero, "Auth:Lockout:LockoutDuration must be positive.")
            .ValidateOnStart();
        services.AddSingleton<ITokenService, JwtTokenService>();

        // Google "Continue with Google" sign-in. ClientId, ClientSecret and the allowed RedirectUris
        // are read from the Google section (with the standard Google__ClientId / Google__ClientSecret
        // environment variables taking precedence over appsettings.*.json), so no secret ever lives
        // in a committed file. Only ClientId is used by the ID-token verifier here (to check the
        // token's audience); the other two document the OAuth configuration for later flows.
        services.AddOptions<GoogleOptions>().Bind(configuration.GetSection(GoogleOptions.SectionName));
        services.AddHttpClient<IGoogleIdTokenVerifier, GoogleIdTokenVerifier>(client =>
            client.BaseAddress = new Uri("https://oauth2.googleapis.com/"));

        // Suspension check on every authenticated request (SuspensionJwtEvents), cached for 30 seconds.
        services.AddMemoryCache();
        services.AddScoped<ISuspensionCheck, CachedSuspensionCheck>();
        services.AddScoped<SuspensionJwtEvents>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((options, jwtOptions) =>
            {
                var jwt = jwtOptions.Value;
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = jwt.Issuer,
                    ValidAudience = jwt.Audience,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)),
                    NameClaimType = "sub",
                    RoleClaimType = "role"
                };
                // A token issued before a suspension stops working at once (not after 15 minutes).
                options.EventsType = typeof(SuspensionJwtEvents);
            });

        services.AddAuthorizationBuilder()
            .AddPolicy("Admin", policy => policy.RequireRole("Admin"));

        return services;
    }
}
