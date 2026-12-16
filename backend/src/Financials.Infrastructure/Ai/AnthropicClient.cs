using System.Net.Http.Headers;
using System.Text.Json.Nodes;
using Financials.Application.Ai;
using Financials.Domain.Ai;
using Microsoft.Extensions.Logging;

namespace Financials.Infrastructure.Ai;

public sealed class AnthropicClient(HttpClient httpClient, ILogger<AnthropicClient> logger)
    : AiClientBase(httpClient, logger)
{
    private const int ThinkingHeadroom = 4000;

    public override AiProvider Provider => AiProvider.Anthropic;

    protected override HttpRequestMessage BuildRequest(AiCredentials credentials, AiPrompt prompt)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "v1/messages");
        request.Headers.Add("x-api-key", credentials.ApiKey);
        request.Headers.Add("anthropic-version", "2023-06-01");
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        return request;
    }

    protected override JsonObject BuildBody(AiCredentials credentials, AiPrompt prompt)
    {
        var content = new JsonArray();

        if (prompt.Document is { } document)
        {
            content.Add(new JsonObject
            {
                ["type"] = "document",
                ["source"] = new JsonObject
                {
                    ["type"] = "base64",
                    ["media_type"] = document.MediaType,
                    ["data"] = Convert.ToBase64String(document.Content)
                }
            });
        }

        content.Add(new JsonObject { ["type"] = "text", ["text"] = prompt.User });

        var body = new JsonObject
        {
            ["model"] = credentials.Model,
            ["max_tokens"] = prompt.MaxOutputTokens,
            ["system"] = prompt.System,
            ["messages"] = new JsonArray(new JsonObject { ["role"] = "user", ["content"] = content })
        };

        if (prompt.Schema is { } schema)
        {
            body["max_tokens"] = prompt.MaxOutputTokens + ThinkingHeadroom;
            body["output_config"] = new JsonObject
            {
                ["format"] = new JsonObject { ["type"] = "json_schema", ["schema"] = schema.Schema.DeepClone() }
            };
        }

        return body;
    }

    protected override AiReply Read(JsonNode? response, AiPrompt prompt)
    {
        var truncated = response?["stop_reason"]?.GetValue<string>() == "max_tokens";
        var blocks = response?["content"]?.AsArray();
        var block = blocks?.FirstOrDefault(candidate => candidate?["type"]?.GetValue<string>() == "text");
        var text = block?["text"]?.GetValue<string>();
        return new AiReply(text, truncated);
    }
}
