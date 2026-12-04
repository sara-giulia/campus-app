using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using CampusMarket.Api.Common.Images;
using CampusMarket.Api.Domain.Photos;
using Microsoft.Extensions.Options;

namespace CampusMarket.Api.Infrastructure.Images;

// Asks a small LLM on Cloudflare Workers AI for the English subject of the picture ("Vând pisică
// persană, 2 ani" → "a persian cat"). Only the title and the start of the description are sent, with
// emails, links and phone numbers taken out first. When the LLM fails, is slow, or answers something that
// is not a short English noun phrase (IllustrationPrompt.CleanSubject), the word list is used instead.
public sealed partial class CloudflarePromptWriter(
    HttpClient httpClient,
    IOptions<ImageGenerationOptions> options,
    ILogger<CloudflarePromptWriter> logger) : IIllustrationPromptWriter
{
    private const int MaxDescriptionLength = 300;

    private const string Instructions =
        "You write the subject of a picture for a second-hand listing written in Romanian. "
        + "Answer with only a short English noun phrase of 2 to 8 words naming the object being sold, "
        + "with its colour or kind when the listing says it. No brand names, no model numbers, no prices, "
        + "no people, no names, no quotes, no full stop. Example: 'Vând pisică' -> a cat";

    public async Task<string> WriteAsync(ImagePrompt prompt, CancellationToken ct = default)
    {
        var subject = await AskAsync(prompt, ct)
                      ?? IllustrationPrompt.SimpleSubject(prompt.Title, prompt.Description, prompt.Category);
        return IllustrationPrompt.FromSubject(subject);
    }

    private async Task<string?> AskAsync(ImagePrompt prompt, CancellationToken ct)
    {
        try
        {
            var request = new TextRequest(
                [new Message("system", Instructions), new Message("user", ListingText(prompt))], MaxTokens: 30);
            using var content = CloudflareImageGenerator.Json(request);
            using var response = await httpClient.PostAsync(
                CloudflareImageGenerator.RunPath(options.Value.Cloudflare, options.Value.Cloudflare.TextModel), content, ct);
            response.EnsureSuccessStatusCode();

            var body = await response.Content.ReadFromJsonAsync<TextResponse>(ct);
            var answer = body?.Result?.Response;
            var subject = IllustrationPrompt.CleanSubject(answer.HasValue && answer.Value.ValueKind == JsonValueKind.String
                ? answer.Value.GetString()
                : null);
            if (subject is not null)
                return subject;

            LogUnusableAnswer(logger);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            // TaskCanceledException is the HttpClient timeout here; a real shutdown is checked below.
            ct.ThrowIfCancellationRequested();
            LogFailed(logger, ex);
        }

        return null;
    }

    private static string ListingText(ImagePrompt prompt)
    {
        var description = IllustrationPrompt.RemovePersonalData(prompt.Description ?? string.Empty);
        if (description.Length > MaxDescriptionLength)
            description = description[..MaxDescriptionLength];

        return $"Title: {IllustrationPrompt.RemovePersonalData(prompt.Title)}\nDescription: {description}";
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The LLM answer is not a usable subject; using the word list")]
    private static partial void LogUnusableAnswer(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The LLM prompt request failed; using the word list")]
    private static partial void LogFailed(ILogger logger, Exception exception);

    private sealed record TextRequest(
        [property: JsonPropertyName("messages")] IReadOnlyList<Message> Messages,
        [property: JsonPropertyName("max_tokens")] int MaxTokens);

    private sealed record Message(
        [property: JsonPropertyName("role")] string Role,
        [property: JsonPropertyName("content")] string Content);

    private sealed record TextResponse([property: JsonPropertyName("result")] TextResult? Result);

    // A JsonElement, because some Workers AI models answer an object instead of a string.
    private sealed record TextResult([property: JsonPropertyName("response")] JsonElement? Response);
}
