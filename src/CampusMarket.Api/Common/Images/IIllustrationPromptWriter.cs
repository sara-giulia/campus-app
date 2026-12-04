namespace CampusMarket.Api.Common.Images;

// Writes the English prompt of an AI illustration from a listing (Domain/Photos/IllustrationPrompt).
// SimplePromptWriter uses only the word list; CloudflarePromptWriter asks an LLM for the subject and uses
// the word list when the LLM fails, so this never fails.
public interface IIllustrationPromptWriter
{
    Task<string> WriteAsync(ImagePrompt prompt, CancellationToken ct = default);
}
