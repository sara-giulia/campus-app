using System.Net;
using System.Text.Json;
using CampusMarket.Api.Common.Help;
using CampusMarket.Api.Infrastructure.Help;
using CampusMarket.UnitTests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace CampusMarket.UnitTests.Infrastructure.Help;

public class GeminiAgentTests
{
    private static readonly AgentToolSchema[] NoTools = Array.Empty<AgentToolSchema>();

    [Fact]
    public async Task Given_ValidResponseWithText_When_Generating_Then_ReturnsThatText()
    {
        var handler = new FakeHttpMessageHandler
        {
            ResponseBody = """{"candidates":[{"content":{"role":"model","parts":[{"text":"Salut"}]}}]}""",
        };
        var agent = BuildAgent(handler);
        var request = new AgentRequest("system", new[] { new AgentMessage(AgentMessageRole.User, Text: "hi") }, NoTools);

        var reply = await agent.GenerateAsync(request, CancellationToken.None);

        reply.Text.Should().Be("Salut");
        reply.ToolCalls.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_ValidResponse_When_Generating_Then_SendsSystemInstructionAndMessagesInPayload()
    {
        var handler = new FakeHttpMessageHandler
        {
            ResponseBody = """{"candidates":[{"content":{"role":"model","parts":[{"text":"ok"}]}}]}""",
        };
        var agent = BuildAgent(handler);
        var request = new AgentRequest("sys", new[] { new AgentMessage(AgentMessageRole.User, Text: "hi") }, NoTools);

        _ = await agent.GenerateAsync(request, CancellationToken.None);

        using var json = JsonDocument.Parse(handler.Requests[0].Body);
        json.RootElement.GetProperty("systemInstruction").GetProperty("parts")[0].GetProperty("text").GetString().Should().Be("sys");
        json.RootElement.GetProperty("contents")[0].GetProperty("role").GetString().Should().Be("user");
        json.RootElement.GetProperty("contents")[0].GetProperty("parts")[0].GetProperty("text").GetString().Should().Be("hi");
    }

    [Fact]
    public async Task Given_ApiKeyConfigured_When_Generating_Then_SendsKeyInGoogleApiKeyHeader()
    {
        var handler = new FakeHttpMessageHandler { ResponseBody = """{"candidates":[]}""" };
        var agent = BuildAgent(handler, apiKey: "secret-key");

        _ = await agent.GenerateAsync(new AgentRequest("", Array.Empty<AgentMessage>(), NoTools), CancellationToken.None);

        handler.Requests[0].Request.Headers.GetValues("x-goog-api-key").Should().ContainSingle().Which.Should().Be("secret-key");
        handler.Requests[0].Request.RequestUri!.ToString().Should().NotContain("key=");
    }

    [Fact]
    public async Task Given_ApiKeyMissing_When_Generating_Then_ThrowsInvalidOperationException()
    {
        var handler = new FakeHttpMessageHandler();
        var agent = BuildAgent(handler, apiKey: "");

        var act = async () => await agent.GenerateAsync(new AgentRequest("", Array.Empty<AgentMessage>(), NoTools), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*Gemini:ApiKey*");
    }

    [Fact]
    public async Task Given_Non200Status_When_Generating_Then_ThrowsHttpRequestException()
    {
        var handler = new FakeHttpMessageHandler { Status = HttpStatusCode.TooManyRequests, ResponseBody = "quota" };
        var agent = BuildAgent(handler);

        var act = async () => await agent.GenerateAsync(new AgentRequest("", Array.Empty<AgentMessage>(), NoTools), CancellationToken.None);

        await act.Should().ThrowAsync<HttpRequestException>().WithMessage("*429*");
    }

    [Fact]
    public async Task Given_ResponseWithFunctionCall_When_Generating_Then_ReturnsToolCallWithArgumentsJson()
    {
        var handler = new FakeHttpMessageHandler
        {
            ResponseBody = """
            {"candidates":[{"content":{"role":"model","parts":[
              {"functionCall":{"name":"search_listings","args":{"query":"iPhone","minPrice":100}}}
            ]}}]}
            """,
        };
        var agent = BuildAgent(handler);

        var reply = await agent.GenerateAsync(new AgentRequest("", Array.Empty<AgentMessage>(), NoTools), CancellationToken.None);

        reply.Text.Should().BeNull();
        reply.ToolCalls.Should().ContainSingle();
        reply.ToolCalls[0].Name.Should().Be("search_listings");
        reply.ToolCalls[0].ArgumentsJson.Should().Contain("iPhone");
    }

    [Fact]
    public async Task Given_FunctionCallWithoutArgs_When_Generating_Then_ReturnsEmptyObjectArguments()
    {
        var handler = new FakeHttpMessageHandler
        {
            ResponseBody = """
            {"candidates":[{"content":{"role":"model","parts":[
              {"functionCall":{"name":"get_my_listings"}}
            ]}}]}
            """,
        };
        var agent = BuildAgent(handler);

        var reply = await agent.GenerateAsync(new AgentRequest("", Array.Empty<AgentMessage>(), NoTools), CancellationToken.None);

        reply.ToolCalls.Should().ContainSingle();
        reply.ToolCalls[0].ArgumentsJson.Should().Be("{}");
    }

    [Fact]
    public async Task Given_FunctionCallAndText_When_Generating_Then_PrefersFunctionCallAsReply()
    {
        var handler = new FakeHttpMessageHandler
        {
            ResponseBody = """
            {"candidates":[{"content":{"role":"model","parts":[
              {"text":"calling tool"},
              {"functionCall":{"name":"search_listings","args":{"query":"x"}}}
            ]}}]}
            """,
        };
        var agent = BuildAgent(handler);

        var reply = await agent.GenerateAsync(new AgentRequest("", Array.Empty<AgentMessage>(), NoTools), CancellationToken.None);

        reply.Text.Should().BeNull();
        reply.ToolCalls.Should().ContainSingle();
    }

    [Fact]
    public async Task Given_ResponseWithNoCandidates_When_Generating_Then_ReturnsEmptyText()
    {
        var handler = new FakeHttpMessageHandler { ResponseBody = """{"candidates":[]}""" };
        var agent = BuildAgent(handler);

        var reply = await agent.GenerateAsync(new AgentRequest("", Array.Empty<AgentMessage>(), NoTools), CancellationToken.None);

        reply.Text.Should().Be(string.Empty);
        reply.ToolCalls.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_ToolResponseMessage_When_Generating_Then_SendsFunctionResponsePart()
    {
        var handler = new FakeHttpMessageHandler
        {
            ResponseBody = """{"candidates":[{"content":{"role":"model","parts":[{"text":"ok"}]}}]}""",
        };
        var agent = BuildAgent(handler);
        var toolResponse = new AgentMessage(
            AgentMessageRole.ToolResponse,
            ToolResponse: new AgentToolResponse("search_listings", "{\"items\":[]}"));
        var request = new AgentRequest("sys", new[] { toolResponse }, NoTools);

        _ = await agent.GenerateAsync(request, CancellationToken.None);

        using var json = JsonDocument.Parse(handler.Requests[0].Body);
        var part = json.RootElement.GetProperty("contents")[0].GetProperty("parts")[0];
        part.GetProperty("functionResponse").GetProperty("name").GetString().Should().Be("search_listings");
    }

    [Fact]
    public async Task Given_ModelMessageWithToolCall_When_Generating_Then_SendsFunctionCallPart()
    {
        var handler = new FakeHttpMessageHandler
        {
            ResponseBody = """{"candidates":[{"content":{"role":"model","parts":[{"text":"ok"}]}}]}""",
        };
        var agent = BuildAgent(handler);
        var modelTurn = new AgentMessage(
            AgentMessageRole.Model,
            ToolCalls: new[] { new AgentToolCall("search_listings", "{\"query\":\"x\"}") });
        var request = new AgentRequest("sys", new[] { modelTurn }, NoTools);

        _ = await agent.GenerateAsync(request, CancellationToken.None);

        using var json = JsonDocument.Parse(handler.Requests[0].Body);
        var part = json.RootElement.GetProperty("contents")[0].GetProperty("parts")[0];
        part.GetProperty("functionCall").GetProperty("name").GetString().Should().Be("search_listings");
    }

    [Fact]
    public async Task Given_ToolsDeclared_When_Generating_Then_SendsFunctionDeclarationsInPayload()
    {
        var handler = new FakeHttpMessageHandler
        {
            ResponseBody = """{"candidates":[{"content":{"role":"model","parts":[{"text":"ok"}]}}]}""",
        };
        var agent = BuildAgent(handler);
        var tool = new AgentToolSchema("search_listings", "desc", """{"type":"object","properties":{"query":{"type":"string"}}}""");
        var request = new AgentRequest("sys", Array.Empty<AgentMessage>(), new[] { tool });

        _ = await agent.GenerateAsync(request, CancellationToken.None);

        using var json = JsonDocument.Parse(handler.Requests[0].Body);
        var decl = json.RootElement.GetProperty("tools")[0].GetProperty("functionDeclarations")[0];
        decl.GetProperty("name").GetString().Should().Be("search_listings");
        decl.GetProperty("description").GetString().Should().Be("desc");
    }

    [Fact]
    public async Task Given_ResponseBodyIsJsonNull_When_Generating_Then_ThrowsEmptyBody()
    {
        var handler = new FakeHttpMessageHandler { ResponseBody = "null" };
        var agent = BuildAgent(handler);

        var act = async () => await agent.GenerateAsync(new AgentRequest("", Array.Empty<AgentMessage>(), NoTools), CancellationToken.None);

        await act.Should().ThrowAsync<HttpRequestException>().WithMessage("*empty body*");
    }

    [Fact]
    public async Task Given_UserMessageWithNullText_When_Generating_Then_SendsEmptyTextPart()
    {
        var handler = new FakeHttpMessageHandler
        {
            ResponseBody = """{"candidates":[{"content":{"role":"model","parts":[{"text":"ok"}]}}]}""",
        };
        var agent = BuildAgent(handler);
        var userTurn = new AgentMessage(AgentMessageRole.User);
        var request = new AgentRequest("sys", new[] { userTurn }, NoTools);

        _ = await agent.GenerateAsync(request, CancellationToken.None);

        using var json = JsonDocument.Parse(handler.Requests[0].Body);
        var parts = json.RootElement.GetProperty("contents")[0].GetProperty("parts");
        parts.GetArrayLength().Should().Be(1);
        parts[0].GetProperty("text").GetString().Should().Be(string.Empty);
    }

    [Fact]
    public async Task Given_ModelMessageWithOnlyText_When_Generating_Then_SendsSingleTextPart()
    {
        var handler = new FakeHttpMessageHandler
        {
            ResponseBody = """{"candidates":[{"content":{"role":"model","parts":[{"text":"ok"}]}}]}""",
        };
        var agent = BuildAgent(handler);
        var modelTurn = new AgentMessage(AgentMessageRole.Model, Text: "previous answer");
        var request = new AgentRequest("sys", new[] { modelTurn }, NoTools);

        _ = await agent.GenerateAsync(request, CancellationToken.None);

        using var json = JsonDocument.Parse(handler.Requests[0].Body);
        var parts = json.RootElement.GetProperty("contents")[0].GetProperty("parts");
        parts.GetArrayLength().Should().Be(1);
        parts[0].GetProperty("text").GetString().Should().Be("previous answer");
    }

    [Fact]
    public async Task Given_ModelMessageWithNoTextAndNoToolCalls_When_Generating_Then_SendsEmptyTextPart()
    {
        var handler = new FakeHttpMessageHandler
        {
            ResponseBody = """{"candidates":[{"content":{"role":"model","parts":[{"text":"ok"}]}}]}""",
        };
        var agent = BuildAgent(handler);
        var emptyModelTurn = new AgentMessage(AgentMessageRole.Model);
        var request = new AgentRequest("sys", new[] { emptyModelTurn }, NoTools);

        _ = await agent.GenerateAsync(request, CancellationToken.None);

        using var json = JsonDocument.Parse(handler.Requests[0].Body);
        var parts = json.RootElement.GetProperty("contents")[0].GetProperty("parts");
        parts.GetArrayLength().Should().Be(1);
        parts[0].GetProperty("text").GetString().Should().Be(string.Empty);
    }

    [Fact]
    public async Task Given_ToolResponseMessageIsNull_When_Generating_Then_SkipsTheMessage()
    {
        var handler = new FakeHttpMessageHandler
        {
            ResponseBody = """{"candidates":[{"content":{"role":"model","parts":[{"text":"ok"}]}}]}""",
        };
        var agent = BuildAgent(handler);
        var orphan = new AgentMessage(AgentMessageRole.ToolResponse);
        var user = new AgentMessage(AgentMessageRole.User, Text: "hi");
        var request = new AgentRequest("sys", new[] { orphan, user }, NoTools);

        _ = await agent.GenerateAsync(request, CancellationToken.None);

        using var json = JsonDocument.Parse(handler.Requests[0].Body);
        var contents = json.RootElement.GetProperty("contents");
        contents.GetArrayLength().Should().Be(1);
        contents[0].GetProperty("parts")[0].GetProperty("text").GetString().Should().Be("hi");
    }

    [Fact]
    public async Task Given_ResponseWithMultipleTextParts_When_Generating_Then_JoinsThemWithNewline()
    {
        var handler = new FakeHttpMessageHandler
        {
            ResponseBody = """
            {"candidates":[{"content":{"role":"model","parts":[
              {"text":"line one"},
              {"text":"line two"}
            ]}}]}
            """,
        };
        var agent = BuildAgent(handler);

        var reply = await agent.GenerateAsync(new AgentRequest("", Array.Empty<AgentMessage>(), NoTools), CancellationToken.None);

        reply.Text.Should().Be("line one\nline two");
        reply.ToolCalls.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_ResponseWithCandidateHavingNullContent_When_Generating_Then_ReturnsEmptyReply()
    {
        var handler = new FakeHttpMessageHandler { ResponseBody = """{"candidates":[{}]}""" };
        var agent = BuildAgent(handler);

        var reply = await agent.GenerateAsync(new AgentRequest("", Array.Empty<AgentMessage>(), NoTools), CancellationToken.None);

        reply.Text.Should().Be(string.Empty);
        reply.ToolCalls.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_ResponseWithCandidateHavingZeroParts_When_Generating_Then_ReturnsEmptyReply()
    {
        var handler = new FakeHttpMessageHandler
        {
            ResponseBody = """{"candidates":[{"content":{"role":"model","parts":[]}}]}""",
        };
        var agent = BuildAgent(handler);

        var reply = await agent.GenerateAsync(new AgentRequest("", Array.Empty<AgentMessage>(), NoTools), CancellationToken.None);

        reply.Text.Should().Be(string.Empty);
        reply.ToolCalls.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_ResponsePartHasNeitherTextNorFunctionCall_When_Generating_Then_IgnoresThePart()
    {
        var handler = new FakeHttpMessageHandler
        {
            ResponseBody = """{"candidates":[{"content":{"role":"model","parts":[{}]}}]}""",
        };
        var agent = BuildAgent(handler);

        var reply = await agent.GenerateAsync(new AgentRequest("", Array.Empty<AgentMessage>(), NoTools), CancellationToken.None);

        reply.Text.Should().Be(string.Empty);
        reply.ToolCalls.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_ToolArgumentsJsonIsNotAnObject_When_Generating_Then_SendsEmptyArgsObject()
    {
        var handler = new FakeHttpMessageHandler
        {
            ResponseBody = """{"candidates":[{"content":{"role":"model","parts":[{"text":"ok"}]}}]}""",
        };
        var agent = BuildAgent(handler);
        var modelTurn = new AgentMessage(
            AgentMessageRole.Model,
            ToolCalls: new[] { new AgentToolCall("search_listings", "null") });
        var request = new AgentRequest("sys", new[] { modelTurn }, NoTools);

        _ = await agent.GenerateAsync(request, CancellationToken.None);

        using var json = JsonDocument.Parse(handler.Requests[0].Body);
        var call = json.RootElement.GetProperty("contents")[0].GetProperty("parts")[0].GetProperty("functionCall");
        call.GetProperty("args").ValueKind.Should().Be(JsonValueKind.Object);
        call.GetProperty("args").EnumerateObject().Should().BeEmpty();
    }

    [Fact]
    public async Task Given_ToolSchemaJsonIsNotAnObject_When_Generating_Then_SendsEmptyParametersObject()
    {
        var handler = new FakeHttpMessageHandler
        {
            ResponseBody = """{"candidates":[{"content":{"role":"model","parts":[{"text":"ok"}]}}]}""",
        };
        var agent = BuildAgent(handler);
        var tool = new AgentToolSchema("broken", "desc", "null");
        var request = new AgentRequest("sys", Array.Empty<AgentMessage>(), new[] { tool });

        _ = await agent.GenerateAsync(request, CancellationToken.None);

        using var json = JsonDocument.Parse(handler.Requests[0].Body);
        var parameters = json.RootElement.GetProperty("tools")[0]
            .GetProperty("functionDeclarations")[0]
            .GetProperty("parameters");
        parameters.ValueKind.Should().Be(JsonValueKind.Object);
        parameters.EnumerateObject().Should().BeEmpty();
    }

    [Fact]
    public async Task Given_FunctionCallWithThoughtSignature_When_Generating_Then_CapturesItOnTheToolCall()
    {
        var handler = new FakeHttpMessageHandler
        {
            ResponseBody = """
            {"candidates":[{"content":{"role":"model","parts":[
              {"thoughtSignature":"sig-abc","functionCall":{"name":"search_listings","args":{"query":"x"}}}
            ]}}]}
            """,
        };
        var agent = BuildAgent(handler);

        var reply = await agent.GenerateAsync(new AgentRequest("", Array.Empty<AgentMessage>(), NoTools), CancellationToken.None);

        reply.ToolCalls.Should().ContainSingle();
        reply.ToolCalls[0].ThoughtSignature.Should().Be("sig-abc");
    }

    [Fact]
    public async Task Given_ModelMessageWithToolCallAndSignature_When_Generating_Then_EchoesSignatureOnThatPart()
    {
        var handler = new FakeHttpMessageHandler
        {
            ResponseBody = """{"candidates":[{"content":{"role":"model","parts":[{"text":"ok"}]}}]}""",
        };
        var agent = BuildAgent(handler);
        var modelTurn = new AgentMessage(
            AgentMessageRole.Model,
            ToolCalls: new[] { new AgentToolCall("search_listings", "{\"query\":\"x\"}", "sig-abc") });
        var request = new AgentRequest("sys", new[] { modelTurn }, NoTools);

        _ = await agent.GenerateAsync(request, CancellationToken.None);

        using var json = JsonDocument.Parse(handler.Requests[0].Body);
        var part = json.RootElement.GetProperty("contents")[0].GetProperty("parts")[0];
        part.GetProperty("functionCall").GetProperty("name").GetString().Should().Be("search_listings");
        part.GetProperty("thoughtSignature").GetString().Should().Be("sig-abc");
    }

    [Fact]
    public async Task Given_ModelMessageWithToolCallWithoutSignature_When_Generating_Then_OmitsThoughtSignatureField()
    {
        var handler = new FakeHttpMessageHandler
        {
            ResponseBody = """{"candidates":[{"content":{"role":"model","parts":[{"text":"ok"}]}}]}""",
        };
        var agent = BuildAgent(handler);
        var modelTurn = new AgentMessage(
            AgentMessageRole.Model,
            ToolCalls: new[] { new AgentToolCall("search_listings", "{\"query\":\"x\"}") });
        var request = new AgentRequest("sys", new[] { modelTurn }, NoTools);

        _ = await agent.GenerateAsync(request, CancellationToken.None);

        using var json = JsonDocument.Parse(handler.Requests[0].Body);
        var part = json.RootElement.GetProperty("contents")[0].GetProperty("parts")[0];
        part.TryGetProperty("thoughtSignature", out _).Should().BeFalse();
    }

    [Fact]
    public async Task Given_ToolResultJsonIsBareNull_When_Generating_Then_SendsEmptyObjectResponse()
    {
        var handler = new FakeHttpMessageHandler
        {
            ResponseBody = """{"candidates":[{"content":{"role":"model","parts":[{"text":"ok"}]}}]}""",
        };
        var agent = BuildAgent(handler);
        var toolResponse = new AgentMessage(
            AgentMessageRole.ToolResponse,
            ToolResponse: new AgentToolResponse("search_listings", "null"));
        var request = new AgentRequest("sys", new[] { toolResponse }, NoTools);

        _ = await agent.GenerateAsync(request, CancellationToken.None);

        using var json = JsonDocument.Parse(handler.Requests[0].Body);
        var response = json.RootElement.GetProperty("contents")[0].GetProperty("parts")[0]
            .GetProperty("functionResponse").GetProperty("response");
        response.ValueKind.Should().Be(JsonValueKind.Object);
        response.EnumerateObject().Should().BeEmpty();
    }

    private static GeminiAgent BuildAgent(FakeHttpMessageHandler messageHandler, string apiKey = "test-key")
    {
        var httpClient = new HttpClient(messageHandler)
        {
            BaseAddress = new Uri("https://generativelanguage.googleapis.com/"),
        };
        var options = Options.Create(new AgentOptions { ApiKey = apiKey, Model = "gemini-3.5-flash-lite" });
        return new GeminiAgent(httpClient, options, NullLogger<GeminiAgent>.Instance);
    }
}
