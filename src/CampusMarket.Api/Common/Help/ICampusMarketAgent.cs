namespace CampusMarket.Api.Common.Help;

// The single port over the LLM: one call returns either a final text answer or a list of
// tool invocations to run before the next call. The slice in Features/Help/Ask owns the
// orchestration loop, so this interface stays provider-neutral.
public interface ICampusMarketAgent
{
    Task<AgentReply> GenerateAsync(AgentRequest request, CancellationToken ct);
}

// What the handler sends to the agent on every call:
// - SystemInstruction: the hard rules (scope + nu halucina). Same across turns.
// - Messages: the running conversation, with any tool-call / tool-response turns already appended.
// - Tools: the schemas the agent is allowed to call this turn.
public sealed record AgentRequest(
    string SystemInstruction,
    IReadOnlyList<AgentMessage> Messages,
    IReadOnlyList<AgentToolSchema> Tools);

// One reply from the agent. Exactly one of Text or ToolCalls is populated:
// - Text: a final answer, no more tool calls. The handler returns it to the user.
// - ToolCalls: the handler must run each tool, append its result as an AgentMessage with
//   Role = AgentMessageRole.ToolResponse, then call GenerateAsync again.
public sealed record AgentReply(string? Text, IReadOnlyList<AgentToolCall> ToolCalls);

// ThoughtSignature is an opaque provider-side blob emitted alongside a tool call on thinking
// models (Gemini 3.x and later). It must be echoed back verbatim on the next request when this
// same tool call is replayed in the model turn, otherwise the API rejects the request with 400
// INVALID_ARGUMENT. Non-thinking models and older providers return null here.
public sealed record AgentToolCall(string Name, string ArgumentsJson, string? ThoughtSignature = null);

// A single conversation turn. The shape is wide on purpose so the Features handler can keep
// one list, append to it, and hand it to the agent again. The Gemini-side adapter maps each
// role onto Gemini's wire format.
public sealed record AgentMessage(
    AgentMessageRole Role,
    string? Text = null,
    IReadOnlyList<AgentToolCall>? ToolCalls = null,
    AgentToolResponse? ToolResponse = null);

public enum AgentMessageRole
{
    User,
    Model,
    ToolResponse,
}

public sealed record AgentToolResponse(string Name, string ResultJson);

// Tool schema exposed to the LLM. Parameters is a JSON Schema object, serialized as a raw
// string so the Features layer can author it as a readable literal without depending on a
// specific JSON object type.
public sealed record AgentToolSchema(string Name, string Description, string ParametersJsonSchema);
