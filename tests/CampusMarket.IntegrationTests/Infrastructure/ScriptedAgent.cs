using CampusMarket.Api.Common.Help;

namespace CampusMarket.IntegrationTests.Infrastructure;

// Replays scripted AgentReplies to the AskHelpHandler so the integration tests never call Gemini.
// Shared by every test of the Help slice through ConfigureTestServices.
public sealed class ScriptedAgent : ICampusMarketAgent
{
    public Queue<AgentReply> Replies { get; } = new();

    public List<AgentRequest> Requests { get; } = new();

    public Exception? Throw { get; set; }

    public Task<AgentReply> GenerateAsync(AgentRequest request, CancellationToken ct)
    {
        Requests.Add(request);
        if (Throw is not null)
            throw Throw;
        if (Replies.Count == 0)
            throw new InvalidOperationException("ScriptedAgent has no more scripted replies.");
        return Task.FromResult(Replies.Dequeue());
    }

    public ScriptedAgent WithText(string text)
    {
        Replies.Enqueue(new AgentReply(text, Array.Empty<AgentToolCall>()));
        return this;
    }

    public ScriptedAgent WithToolCalls(params AgentToolCall[] toolCalls)
    {
        Replies.Enqueue(new AgentReply(null, toolCalls));
        return this;
    }
}
