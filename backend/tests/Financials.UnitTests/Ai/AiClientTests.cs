using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Financials.Application.Ai;
using Financials.Domain.Ai;
using Financials.Infrastructure.Ai;
using Microsoft.Extensions.Logging;
using Shouldly;

namespace Financials.UnitTests.Ai;

public sealed class AiClientTests
{
    private const string Key = "sk-very-secret-key-9876";
    private const string ProviderBody = """{"error":{"message":"leaked sk-very-secret-key-9876 and details"}}""";

    private static readonly AiPrompt Prompt = new("system text", "user text", 32);

    [Fact]
    public async Task Should_SendAnthropicRequestAndReadText()
    {
        var handler = new StubHandler(HttpStatusCode.OK, """{"content":[{"type":"text","text":"ok"}]}""");
        var client = new AnthropicClient(Http(handler), new ListLogger<AnthropicClient>());

        var text = await client.CompleteAsync(new AiCredentials("claude-test", Key), Prompt, CancellationToken.None);

        text.ShouldBe("ok");
        handler.Request!.RequestUri!.AbsolutePath.ShouldBe("/v1/messages");
        handler.Request.Headers.GetValues("x-api-key").Single().ShouldBe(Key);
        handler.Request.Headers.GetValues("anthropic-version").ShouldNotBeEmpty();
        var body = JsonNode.Parse(handler.Body!)!;
        body["model"]!.GetValue<string>().ShouldBe("claude-test");
        body["max_tokens"]!.GetValue<int>().ShouldBe(32);
        body["system"]!.GetValue<string>().ShouldBe("system text");
        body["messages"]![0]!["content"]![0]!["text"]!.GetValue<string>().ShouldBe("user text");
    }

    [Fact]
    public async Task Should_SendOpenAiRequestAndReadText()
    {
        var handler = new StubHandler(HttpStatusCode.OK, """{"choices":[{"message":{"content":"ok"}}]}""");
        var client = new OpenAiClient(Http(handler), new ListLogger<OpenAiClient>());

        var text = await client.CompleteAsync(new AiCredentials("gpt-test", Key), Prompt, CancellationToken.None);

        text.ShouldBe("ok");
        handler.Request!.RequestUri!.AbsolutePath.ShouldBe("/v1/chat/completions");
        handler.Request.Headers.Authorization!.ToString().ShouldBe($"Bearer {Key}");
        var body = JsonNode.Parse(handler.Body!)!;
        body["model"]!.GetValue<string>().ShouldBe("gpt-test");
        body["max_completion_tokens"]!.GetValue<int>().ShouldBe(32);
        body["messages"]![0]!["role"]!.GetValue<string>().ShouldBe("system");
        body["messages"]![1]!["content"]!.GetValue<string>().ShouldBe("user text");
    }

    [Fact]
    public async Task Should_SendGeminiRequestAndReadText()
    {
        var handler = new StubHandler(HttpStatusCode.OK, """{"candidates":[{"content":{"parts":[{"text":"ok"}]}}]}""");
        var client = new GeminiClient(Http(handler), new ListLogger<GeminiClient>());

        var text = await client.CompleteAsync(new AiCredentials("gemini-test", Key), Prompt, CancellationToken.None);

        text.ShouldBe("ok");
        handler.Request!.RequestUri!.AbsolutePath.ShouldBe("/v1beta/models/gemini-test:generateContent");
        handler.Request.RequestUri.Query.ShouldNotContain(Key);
        handler.Request.Headers.GetValues("x-goog-api-key").Single().ShouldBe(Key);
        var body = JsonNode.Parse(handler.Body!)!;
        body["systemInstruction"]!["parts"]![0]!["text"]!.GetValue<string>().ShouldBe("system text");
        body["contents"]![0]!["parts"]![0]!["text"]!.GetValue<string>().ShouldBe("user text");
        body["generationConfig"]!["maxOutputTokens"]!.GetValue<int>().ShouldBe(32);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, AiFailure.InvalidKey)]
    [InlineData(HttpStatusCode.Forbidden, AiFailure.InvalidKey)]
    [InlineData(HttpStatusCode.NotFound, AiFailure.UnknownModel)]
    [InlineData(HttpStatusCode.TooManyRequests, AiFailure.RateLimited)]
    [InlineData(HttpStatusCode.InternalServerError, AiFailure.Unavailable)]
    [InlineData(HttpStatusCode.BadGateway, AiFailure.Unavailable)]
    [InlineData(HttpStatusCode.BadRequest, AiFailure.Unexpected)]
    public async Task Should_MapStatusToFailure_ForEveryProvider(HttpStatusCode status, AiFailure expected)
    {
        foreach (var client in Clients(new StubHandler(status, ProviderBody), new ListLogger<AiClientTests>()))
        {
            var exception = await Should.ThrowAsync<AiProviderException>(() =>
                client.CompleteAsync(new AiCredentials("model-x", Key), Prompt, CancellationToken.None));

            exception.Failure.ShouldBe(expected, client.Provider.ToString());
        }
    }

    [Fact]
    public async Task Should_MapInvalidGeminiKey_When_BadRequestNamesTheKey()
    {
        var handler = new StubHandler(HttpStatusCode.BadRequest, """{"error":{"details":[{"reason":"API_KEY_INVALID"}]}}""");
        var client = new GeminiClient(Http(handler), new ListLogger<GeminiClient>());

        var exception = await Should.ThrowAsync<AiProviderException>(() =>
            client.CompleteAsync(new AiCredentials("model-x", Key), Prompt, CancellationToken.None));

        exception.Failure.ShouldBe(AiFailure.InvalidKey);
    }

    [Fact]
    public async Task Should_FailAsUnavailable_When_ConnectionFails()
    {
        foreach (var client in Clients(new StubHandler(new HttpRequestException("boom " + Key)), new ListLogger<AiClientTests>()))
        {
            var exception = await Should.ThrowAsync<AiProviderException>(() =>
                client.CompleteAsync(new AiCredentials("model-x", Key), Prompt, CancellationToken.None));

            exception.Failure.ShouldBe(AiFailure.Unavailable);
        }
    }

    [Fact]
    public async Task Should_FailAsUnexpected_When_ResponseIsNotTheExpectedJson()
    {
        foreach (var client in Clients(new StubHandler(HttpStatusCode.OK, "not json"), new ListLogger<AiClientTests>()))
        {
            var exception = await Should.ThrowAsync<AiProviderException>(() =>
                client.CompleteAsync(new AiCredentials("model-x", Key), Prompt, CancellationToken.None));

            exception.Failure.ShouldBe(AiFailure.Unexpected);
        }
    }

    [Theory]
    [InlineData("../other")]
    [InlineData("model with space")]
    [InlineData("a/b")]
    [InlineData("")]
    public async Task Should_RejectModel_When_ItCouldChangeTheRequestPath(string model)
    {
        var handler = new StubHandler(HttpStatusCode.OK, "{}");
        var client = new GeminiClient(Http(handler), new ListLogger<GeminiClient>());

        var exception = await Should.ThrowAsync<AiProviderException>(() =>
            client.CompleteAsync(new AiCredentials(model, Key), Prompt, CancellationToken.None));

        exception.Failure.ShouldBe(AiFailure.UnknownModel);
        handler.Request.ShouldBeNull();
    }

    [Fact]
    public async Task Should_NotLeakTheKeyOrProviderBody_When_AnyProviderFails()
    {
        var logger = new ListLogger<AiClientTests>();
        var failures = new List<AiProviderException>();

        foreach (var status in new[] { HttpStatusCode.Unauthorized, HttpStatusCode.NotFound, HttpStatusCode.InternalServerError })
        {
            foreach (var client in Clients(new StubHandler(status, ProviderBody), logger))
            {
                failures.Add(await Should.ThrowAsync<AiProviderException>(() =>
                    client.CompleteAsync(new AiCredentials("model-x", Key), Prompt, CancellationToken.None)));
            }
        }

        failures.Count.ShouldBe(9);
        logger.Messages.ShouldNotBeEmpty();

        foreach (var text in logger.Messages.Concat(failures.Select(failure => failure.ToString())))
        {
            text.ShouldNotContain(Key);
            text.ShouldNotContain("leaked");
            text.ShouldNotContain("details");
        }
    }

    private static IEnumerable<AiClientBase> Clients(StubHandler handler, ILogger logger) =>
    [
        new AnthropicClient(Http(handler), new Forward<AnthropicClient>(logger)),
        new OpenAiClient(Http(handler), new Forward<OpenAiClient>(logger)),
        new GeminiClient(Http(handler), new Forward<GeminiClient>(logger))
    ];

    internal static HttpClient Http(HttpMessageHandler handler) =>
        new(handler, disposeHandler: false) { BaseAddress = new Uri("https://provider.test/") };

    internal sealed class StubHandler : HttpMessageHandler
    {
        private readonly HttpStatusCode status;
        private readonly string content;
        private readonly Exception? failure;

        public StubHandler(HttpStatusCode status, string content)
        {
            this.status = status;
            this.content = content;
        }

        public StubHandler(Exception failure)
        {
            this.failure = failure;
            content = string.Empty;
        }

        public HttpRequestMessage? Request { get; private set; }

        public string? Body { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Request = request;
            Body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);

            if (failure is not null)
            {
                throw failure;
            }

            return new HttpResponseMessage(status) { Content = new StringContent(content, Encoding.UTF8, "application/json") };
        }
    }

    private sealed class Forward<T>(ILogger inner) : ILogger<T>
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

public sealed class ListLogger<T> : ILogger<T>
{
    public List<string> Messages { get; } = [];

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter) =>
        Messages.Add(formatter(state, exception) + exception);
}
