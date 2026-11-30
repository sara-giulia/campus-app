using CampusMarket.Api.Common.Images;
using CampusMarket.Api.Domain.Photos;

namespace CampusMarket.Api.Infrastructure.Images;

// The prompt from the word list only, without an LLM (Ollama, Cloudflare without the text model).
public sealed class SimplePromptWriter : IIllustrationPromptWriter
{
    public Task<string> WriteAsync(ImagePrompt prompt, CancellationToken ct = default) =>
        Task.FromResult(IllustrationPrompt.Simple(prompt.Title, prompt.Description, prompt.Category));
}
