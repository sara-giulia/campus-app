using CampusMarket.Api.Common.Help;

namespace CampusMarket.UnitTests.Fakes;

// Replays scripted replies to the orchestrator in AskHelpHandler. Queue one AgentReply per expected
// GenerateAsync call; when there are no more, the next call throws InvalidOperationException so a
// drifted test fails fast. ThrowOnCall throws on the first call (to cover the 503 branch); ThrowOnLastCall
// throws after Replies is exhausted (never used here but kept symmetric with other agent fakes).
public sealed class FakeCampusMarketAgent : ICampusMarketAgent
{
    public Queue<AgentReply> Replies { get; } = new();

    public List<AgentRequest> Requests { get; } = new();

    public Exception? ThrowOnCall { get; set; }

    public int CallCount => Requests.Count;

    public Task<AgentReply> GenerateAsync(AgentRequest request, CancellationToken ct)
    {
        Requests.Add(request);
        if (ThrowOnCall is not null)
            throw ThrowOnCall;
        if (Replies.Count == 0)
            throw new InvalidOperationException("FakeCampusMarketAgent has no more scripted replies.");
        return Task.FromResult(Replies.Dequeue());
    }

    public FakeCampusMarketAgent WithText(string text)
    {
        Replies.Enqueue(new AgentReply(text, Array.Empty<AgentToolCall>()));
        return this;
    }

    public FakeCampusMarketAgent WithToolCalls(params AgentToolCall[] toolCalls)
    {
        Replies.Enqueue(new AgentReply(null, toolCalls));
        return this;
    }
}
