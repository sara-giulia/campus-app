using System.IO;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Domain.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Payments.StripeWebhook;

public static class StripeWebhookEndpoint
{
    public const string StripeSignatureHeader = "Stripe-Signature";

    public static void Map(RouteGroupBuilder group)
    {
        // Unauthenticated: Stripe does not send an Authorization header. Authenticity is proven by
        // the Stripe-Signature header; see StripeWebhookHandler.
        group.MapPost("/stripe/webhook", Handle)
            .WithName("StripeWebhook")
            .AllowAnonymous();
    }

    private static async Task<Results<Ok, NotFound<Error>, BadRequest<Error>>> Handle(
        HttpRequest request,
        ICommandHandler<StripeWebhookCommand, int> handler,
        CancellationToken ct)
    {
        using var reader = new StreamReader(request.Body);
        var payload = await reader.ReadToEndAsync(ct);
        var signature = request.Headers[StripeSignatureHeader].ToString();

        var result = await handler.HandleAsync(new StripeWebhookCommand(payload, signature), ct);

        if (result.IsFailure)
            return result.Error.Type switch
            {
                ErrorType.NotFound => TypedResults.NotFound(result.Error),
                _ => TypedResults.BadRequest(result.Error)
            };

        return TypedResults.Ok();
    }
}
