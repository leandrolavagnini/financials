using System.Net;
using System.Text.Json.Nodes;
using Financials.Application.Ai;
using Financials.Infrastructure.Ai;
using Microsoft.Extensions.Logging;
using Shouldly;
using static Financials.UnitTests.Ai.AiClientTests;

namespace Financials.UnitTests.Ai;

public sealed class AiStructuredClientTests
{
    private const string Key = "sk-very-secret-key-9876";
    private const string Secret = "SECRET-STATEMENT-CONTENT";

    private static readonly byte[] Pdf = "%PDF-1.4 fake"u8.ToArray();
    private static readonly string PdfBase64 = Convert.ToBase64String(Pdf);

    private static readonly AiJsonSchema Schema = new(
        "entries",
        new JsonObject
        {
            ["type"] = "object",
            ["properties"] = new JsonObject { ["items"] = new JsonObject { ["type"] = "array" } },
            ["required"] = new JsonArray("items"),
            ["additionalProperties"] = false
        });

    private static readonly AiPrompt Prompt = new(
        "system text",
        "user text",
        4000,
        new AiDocument(Pdf, "application/pdf"),
        Schema);

    [Fact]
    public async Task Should_SendPdfAndJsonSchema_ToAnthropic()
    {
        var handler = new StubHandler(
            HttpStatusCode.OK,
            """{"stop_reason":"end_turn","content":[{"type":"thinking","thinking":""},{"type":"text","text":"{\"items\":[1]}"}]}""");
        var client = new AnthropicClient(Http(handler), new ListLogger<AnthropicClient>());

        var text = await client.CompleteAsync(new AiCredentials("claude-x", Key), Prompt, CancellationToken.None);

        JsonNode.Parse(text)!["items"]![0]!.GetValue<int>().ShouldBe(1);
        var body = JsonNode.Parse(handler.Body!)!;
        var content = body["messages"]![0]!["content"]!;
        content[0]!["type"]!.GetValue<string>().ShouldBe("document");
        content[0]!["source"]!["media_type"]!.GetValue<string>().ShouldBe("application/pdf");
        content[0]!["source"]!["data"]!.GetValue<string>().ShouldBe(PdfBase64);
        content[1]!["text"]!.GetValue<string>().ShouldBe("user text");
        var format = body["output_config"]!["format"]!;
        format["type"]!.GetValue<string>().ShouldBe("json_schema");
        format["schema"]!["type"]!.GetValue<string>().ShouldBe("object");
        body["tools"].ShouldBeNull();
        body["tool_choice"].ShouldBeNull();
        body["max_tokens"]!.GetValue<int>().ShouldBe(8000);
    }

    [Fact]
    public async Task Should_SendPdfAndStrictSchema_ToOpenAi()
    {
        var handler = new StubHandler(
            HttpStatusCode.OK,
            """{"choices":[{"finish_reason":"stop","message":{"content":"{\"items\":[1]}"}}]}""");
        var client = new OpenAiClient(Http(handler), new ListLogger<OpenAiClient>());

        var text = await client.CompleteAsync(new AiCredentials("gpt-x", Key), Prompt, CancellationToken.None);

        JsonNode.Parse(text)!["items"]![0]!.GetValue<int>().ShouldBe(1);
        var body = JsonNode.Parse(handler.Body!)!;
        var user = body["messages"]![1]!["content"]!;
        user[0]!["type"]!.GetValue<string>().ShouldBe("file");
        user[0]!["file"]!["file_data"]!.GetValue<string>().ShouldBe($"data:application/pdf;base64,{PdfBase64}");
        user[1]!["text"]!.GetValue<string>().ShouldBe("user text");
        body["response_format"]!["type"]!.GetValue<string>().ShouldBe("json_schema");
        body["response_format"]!["json_schema"]!["strict"]!.GetValue<bool>().ShouldBeTrue();
        body["response_format"]!["json_schema"]!["name"]!.GetValue<string>().ShouldBe("entries");
        body["response_format"]!["json_schema"]!["schema"]!["type"]!.GetValue<string>().ShouldBe("object");
    }

    [Fact]
    public async Task Should_SendPdfAndJsonSchema_ToGemini()
    {
        var handler = new StubHandler(
            HttpStatusCode.OK,
            """{"candidates":[{"finishReason":"STOP","content":{"parts":[{"text":"{\"items\":[1]}"}]}}]}""");
        var client = new GeminiClient(Http(handler), new ListLogger<GeminiClient>());

        var text = await client.CompleteAsync(new AiCredentials("gemini-x", Key), Prompt, CancellationToken.None);

        JsonNode.Parse(text)!["items"]![0]!.GetValue<int>().ShouldBe(1);
        var body = JsonNode.Parse(handler.Body!)!;
        var parts = body["contents"]![0]!["parts"]!;
        parts[0]!["inline_data"]!["mime_type"]!.GetValue<string>().ShouldBe("application/pdf");
        parts[0]!["inline_data"]!["data"]!.GetValue<string>().ShouldBe(PdfBase64);
        parts[1]!["text"]!.GetValue<string>().ShouldBe("user text");
        var generation = body["generationConfig"]!;
        generation["responseMimeType"]!.GetValue<string>().ShouldBe("application/json");
        generation["responseJsonSchema"]!["type"]!.GetValue<string>().ShouldBe("object");
        generation["maxOutputTokens"]!.GetValue<int>().ShouldBe(4000);
    }

    [Theory]
    [InlineData("anthropic", """{"stop_reason":"max_tokens","content":[{"type":"text","text":"SECRET-STATEMENT-CONTENT"}]}""")]
    [InlineData("anthropic", """{"stop_reason":"end_turn","content":[{"type":"thinking","thinking":"SECRET-STATEMENT-CONTENT"}]}""")]
    [InlineData("anthropic", """{"content":[]}""")]
    [InlineData("openai", """{"choices":[{"finish_reason":"length","message":{"content":"{\"items\":[\"SECRET-STATEMENT-CONTENT"}}]}""")]
    [InlineData("openai", """{"choices":[{"finish_reason":"stop","message":{"content":null,"refusal":"SECRET-STATEMENT-CONTENT"}}]}""")]
    [InlineData("openai", """{"choices":[]}""")]
    [InlineData("gemini", """{"candidates":[{"finishReason":"MAX_TOKENS","content":{"parts":[{"text":"{\"items\":[\"SECRET-STATEMENT-CONTENT"}]}}]}""")]
    [InlineData("gemini", """{"candidates":[{"finishReason":"SAFETY","content":{"parts":[{"text":"SECRET-STATEMENT-CONTENT"}]}}]}""")]
    [InlineData("gemini", """{"candidates":[]}""")]
    public async Task Should_FailAsProviderError_WithoutExposingContent_When_OutputIsTruncatedOrMissing(
        string provider,
        string response)
    {
        var logger = new ListLogger<AiStructuredClientTests>();
        var handler = new StubHandler(HttpStatusCode.OK, response);
        AiClientBase client = provider switch
        {
            "anthropic" => new AnthropicClient(Http(handler), new Forwarding<AnthropicClient>(logger)),
            "openai" => new OpenAiClient(Http(handler), new Forwarding<OpenAiClient>(logger)),
            _ => new GeminiClient(Http(handler), new Forwarding<GeminiClient>(logger))
        };

        var exception = await Should.ThrowAsync<AiProviderException>(() =>
            client.CompleteAsync(new AiCredentials("model-x", Key), Prompt, CancellationToken.None));

        exception.Failure.ShouldBe(AiFailure.Unexpected);
        exception.ToString().ShouldNotContain(Secret);
        logger.Messages.ShouldNotBeEmpty();
        logger.Messages.ShouldAllBe(message => !message.Contains(Secret) && !message.Contains(Key));
    }

    [Fact]
    public async Task Should_AcceptEmptyOrTruncatedText_When_NoSchemaWasRequested()
    {
        var handler = new StubHandler(
            HttpStatusCode.OK,
            """{"choices":[{"finish_reason":"length","message":{"content":""}}]}""");
        var client = new OpenAiClient(Http(handler), new ListLogger<OpenAiClient>());

        var text = await client.CompleteAsync(
            new AiCredentials("gpt-x", Key),
            new AiPrompt("system", "ping", 64),
            CancellationToken.None);

        text.ShouldBeEmpty();
        JsonNode.Parse(handler.Body!)!["response_format"].ShouldBeNull();
        JsonNode.Parse(handler.Body!)!["messages"]![1]!["content"]!.GetValue<string>().ShouldBe("ping");
    }

    [Fact]
    public async Task Should_NotSendDocumentOrSchema_When_PromptHasNone()
    {
        var handler = new StubHandler(HttpStatusCode.OK, """{"content":[{"type":"text","text":"ok"}]}""");
        var client = new AnthropicClient(Http(handler), new ListLogger<AnthropicClient>());

        var text = await client.CompleteAsync(
            new AiCredentials("claude-x", Key),
            new AiPrompt("system", "ping", 64),
            CancellationToken.None);

        text.ShouldBe("ok");
        var body = JsonNode.Parse(handler.Body!)!;
        body["tools"].ShouldBeNull();
        body["output_config"].ShouldBeNull();
        body["messages"]![0]!["content"]!.AsArray().Count.ShouldBe(1);
    }

    private sealed class Forwarding<T>(ILogger inner) : ILogger<T>
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter) =>
            inner.Log(logLevel, eventId, state, exception, formatter);
    }
}
