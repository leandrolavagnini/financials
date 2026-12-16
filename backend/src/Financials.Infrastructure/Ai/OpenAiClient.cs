using System.Net.Http.Headers;
using System.Text.Json.Nodes;
using Financials.Application.Ai;
using Financials.Domain.Ai;
using Microsoft.Extensions.Logging;

namespace Financials.Infrastructure.Ai;

public sealed class OpenAiClient(HttpClient httpClient, ILogger<OpenAiClient> logger)
    : AiClientBase(httpClient, logger)
{
    public override AiProvider Provider => AiProvider.OpenAi;

    protected override HttpRequestMessage BuildRequest(AiCredentials credentials, AiPrompt prompt)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "v1/chat/completions");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", credentials.ApiKey);
        return request;
    }

    protected override JsonObject BuildBody(AiCredentials credentials, AiPrompt prompt)
    {
        JsonNode user = prompt.User;

        if (prompt.Document is { } document)
        {
            user = new JsonArray(
                new JsonObject
                {
                    ["type"] = "file",
                    ["file"] = new JsonObject
                    {
                        ["filename"] = "document.pdf",
                        ["file_data"] = $"data:{document.MediaType};base64,{Convert.ToBase64String(document.Content)}"
                    }
                },
                new JsonObject { ["type"] = "text", ["text"] = prompt.User });
        }

        var body = new JsonObject
        {
            ["model"] = credentials.Model,
            ["max_completion_tokens"] = prompt.MaxOutputTokens,
            ["messages"] = new JsonArray(
                new JsonObject { ["role"] = "system", ["content"] = prompt.System },
                new JsonObject { ["role"] = "user", ["content"] = user })
        };

        if (prompt.Schema is { } schema)
        {
            body["response_format"] = new JsonObject
            {
                ["type"] = "json_schema",
                ["json_schema"] = new JsonObject
                {
                    ["name"] = schema.Name,
                    ["strict"] = true,
                    ["schema"] = schema.Schema.DeepClone()
                }
            };
        }

        return body;
    }

    protected override AiReply Read(JsonNode? response, AiPrompt prompt)
    {
        var choice = First(response?["choices"]);
        var refused = choice?["message"]?["refusal"] is not null;
        var truncated = refused || choice?["finish_reason"]?.GetValue<string>() == "length";
        return new AiReply(choice?["message"]?["content"]?.GetValue<string>(), truncated);
    }
}
