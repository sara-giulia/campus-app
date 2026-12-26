using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using CampusMarket.Api.Common.Help;
using Microsoft.Extensions.Options;

namespace CampusMarket.Api.Infrastructure.Help;

// ICampusMarketAgent over Google Gemini's generateContent HTTP API. Only one method, used by
// the Features/Help/Ask handler inside its tool-loop; the handler owns the loop, this class
// only translates one AgentRequest into one wire call and back.
//
// Free tier: gemini-3.5-flash-lite on the public v1beta endpoint, 15 requests/min and 1500/day.
// The API key is read from Options at every call so a secret rotated through env vars takes
// effect without restarting; it is never embedded in the committed configuration.
public sealed partial class GeminiAgent(
    HttpClient httpClient,
    IOptions<AgentOptions> options,
    ILogger<GeminiAgent> logger) : ICampusMarketAgent
{
    private const string EndpointTemplate = "v1beta/models/{0}:generateContent";

    private static readonly JsonSerializerOptions WireOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public async Task<AgentReply> GenerateAsync(AgentRequest request, CancellationToken ct)
    {
        var settings = options.Value;
        if (string.IsNullOrWhiteSpace(settings.ApiKey))
            throw new InvalidOperationException("Gemini:ApiKey is not configured. Set the Gemini__ApiKey environment variable or add it to user secrets.");

        var payload = BuildPayload(request);
        var endpoint = string.Format(System.Globalization.CultureInfo.InvariantCulture, EndpointTemplate, settings.Model);

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = JsonContent.Create(payload, options: WireOptions),
        };
        httpRequest.Headers.Add("x-goog-api-key", settings.ApiKey);

        using var response = await httpClient.SendAsync(httpRequest, ct);
        if (!response.IsSuccessStatusCode)
        {
            var status = (int)response.StatusCode;
            var body = await response.Content.ReadAsStringAsync(ct);
            LogFailure(logger, status, body);
            throw new HttpRequestException($"Gemini rejected the request with status {status}.");
        }

        var reply = await response.Content.ReadFromJsonAsync<GeminiResponse>(WireOptions, ct)
                    ?? throw new HttpRequestException("Gemini returned an empty body.");

        return Translate(reply);
    }

    private static GeminiRequest BuildPayload(AgentRequest request)
    {
        var contents = new List<GeminiContent>(request.Messages.Count);
        foreach (var message in request.Messages)
        {
            switch (message.Role)
            {
                case AgentMessageRole.User:
                    contents.Add(new GeminiContent("user", [new GeminiPart { Text = message.Text ?? string.Empty }]));
                    break;

                case AgentMessageRole.Model:
                    var modelParts = new List<GeminiPart>();
                    if (!string.IsNullOrEmpty(message.Text))
                        modelParts.Add(new GeminiPart { Text = message.Text });
                    if (message.ToolCalls is not null)
                    {
                        foreach (var call in message.ToolCalls)
                            modelParts.Add(new GeminiPart
                            {
                                FunctionCall = new GeminiFunctionCall(call.Name, ParseArgs(call.ArgumentsJson)),
                                ThoughtSignature = call.ThoughtSignature,
                            });
                    }
                    if (modelParts.Count == 0)
                        modelParts.Add(new GeminiPart { Text = string.Empty });
                    contents.Add(new GeminiContent("model", modelParts));
                    break;

                case AgentMessageRole.ToolResponse when message.ToolResponse is not null:
                    contents.Add(new GeminiContent("user", [new GeminiPart
                    {
                        FunctionResponse = new GeminiFunctionResponse(
                            message.ToolResponse.Name,
                            ParseResult(message.ToolResponse.ResultJson)),
                    }]));
                    break;
            }
        }

        GeminiToolConfig[]? tools = null;
        if (request.Tools.Count > 0)
        {
            var declarations = new List<GeminiFunctionDeclaration>(request.Tools.Count);
            foreach (var tool in request.Tools)
            {
                declarations.Add(new GeminiFunctionDeclaration(
                    tool.Name,
                    tool.Description,
                    ParseSchema(tool.ParametersJsonSchema)));
            }
            tools = [new GeminiToolConfig(declarations)];
        }

        return new GeminiRequest(
            new GeminiContent("user", [new GeminiPart { Text = request.SystemInstruction }]),
            contents,
            tools);
    }

    private static AgentReply Translate(GeminiResponse response)
    {
        var candidate = response.Candidates is { Count: > 0 } ? response.Candidates[0] : null;
        var parts = candidate?.Content?.Parts;
        if (parts is null || parts.Count == 0)
            return new AgentReply(string.Empty, []);

        var textBuilder = new System.Text.StringBuilder();
        var toolCalls = new List<AgentToolCall>();

        foreach (var part in parts)
        {
            if (part.FunctionCall is not null)
            {
                var argsJson = part.FunctionCall.Args is null
                    ? "{}"
                    : part.FunctionCall.Args.ToJsonString();
                toolCalls.Add(new AgentToolCall(part.FunctionCall.Name, argsJson, part.ThoughtSignature));
            }
            else if (!string.IsNullOrEmpty(part.Text))
            {
                if (textBuilder.Length > 0)
                    textBuilder.Append('\n');
                textBuilder.Append(part.Text);
            }
        }

        if (toolCalls.Count > 0)
            return new AgentReply(null, toolCalls);

        return new AgentReply(textBuilder.ToString(), []);
    }

    private static JsonObject ParseSchema(string json) =>
        (JsonNode.Parse(json) as JsonObject) ?? new JsonObject();

    private static JsonObject ParseArgs(string json) =>
        (JsonNode.Parse(json) as JsonObject) ?? new JsonObject();

    private static JsonNode ParseResult(string json) =>
        JsonNode.Parse(json) ?? new JsonObject();

    [LoggerMessage(Level = LogLevel.Error, Message = "Gemini generateContent failed with status {StatusCode}: {Body}")]
    private static partial void LogFailure(ILogger logger, int statusCode, string body);

    // Wire DTOs (snake_case is handled by the Web default + our JsonPropertyName hints).
    private sealed record GeminiRequest(
        [property: JsonPropertyName("systemInstruction")] GeminiContent SystemInstruction,
        [property: JsonPropertyName("contents")] IReadOnlyList<GeminiContent> Contents,
        [property: JsonPropertyName("tools"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GeminiToolConfig[]? Tools);

    private sealed record GeminiContent(
        [property: JsonPropertyName("role")] string Role,
        [property: JsonPropertyName("parts")] IReadOnlyList<GeminiPart> Parts);

    private sealed class GeminiPart
    {
        [JsonPropertyName("text"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Text { get; set; }

        [JsonPropertyName("functionCall"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public GeminiFunctionCall? FunctionCall { get; set; }

        [JsonPropertyName("functionResponse"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public GeminiFunctionResponse? FunctionResponse { get; set; }

        [JsonPropertyName("thoughtSignature"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? ThoughtSignature { get; set; }
    }

    private sealed record GeminiFunctionCall(
        [property: JsonPropertyName("name")] string Name,
        [property: JsonPropertyName("args")] JsonObject? Args);

    private sealed record GeminiFunctionResponse(
        [property: JsonPropertyName("name")] string Name,
        [property: JsonPropertyName("response")] JsonNode Response);

    private sealed record GeminiToolConfig(
        [property: JsonPropertyName("functionDeclarations")] IReadOnlyList<GeminiFunctionDeclaration> FunctionDeclarations);

    private sealed record GeminiFunctionDeclaration(
        [property: JsonPropertyName("name")] string Name,
        [property: JsonPropertyName("description")] string Description,
        [property: JsonPropertyName("parameters")] JsonObject Parameters);

    private sealed record GeminiResponse(
        [property: JsonPropertyName("candidates")] IReadOnlyList<GeminiCandidate>? Candidates);

    private sealed record GeminiCandidate(
        [property: JsonPropertyName("content")] GeminiContent? Content);
}
