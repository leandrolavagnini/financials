using System.Net;
using System.Text.Json.Nodes;
using Financials.Application.Ai;
using Financials.Domain.Ai;
using Microsoft.Extensions.Logging;

namespace Financials.Infrastructure.Ai;

public sealed class GeminiClient(HttpClient httpClient, ILogger<GeminiClient> logger)
    : AiClientBase(httpClient, logger)
{
    public override AiProvider Provider => AiProvider.Gemini;

    protected override HttpRequestMessage BuildRequest(AiCredentials credentials, AiPrompt prompt)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, $"v1beta/models/{credentials.Model}:generateContent");
        request.Headers.Add("x-goog-api-key", credentials.ApiKey);
        return request;
    }

    protected override JsonObject BuildBody(AiCredentials credentials, AiPrompt prompt)
    {
        var parts = new JsonArray();

        if (prompt.Document is { } document)
        {
            parts.Add(new JsonObject
            {
                ["inline_data"] = new JsonObject
                {
                    ["mime_type"] = document.MediaType,
                    ["data"] = Convert.ToBase64String(document.Content)
                }
            });
        }

        parts.Add(new JsonObject { ["text"] = prompt.User });

        var generation = new JsonObject { ["maxOutputTokens"] = prompt.MaxOutputTokens };

        if (prompt.Schema is { } schema)
        {
            generation["responseMimeType"] = "application/json";
            generation["responseJsonSchema"] = schema.Schema.DeepClone();
        }

        return new JsonObject
        {
            ["systemInstruction"] = new JsonObject
            {
                ["parts"] = new JsonArray(new JsonObject { ["text"] = prompt.System })
            },
            ["contents"] = new JsonArray(new JsonObject { ["role"] = "user", ["parts"] = parts }),
            ["generationConfig"] = generation
        };
    }

    protected override AiReply Read(JsonNode? response, AiPrompt prompt)
    {
        var candidate = First(response?["candidates"]);
        var truncated = candidate?["finishReason"]?.GetValue<string>() is "MAX_TOKENS" or "SAFETY" or "RECITATION";
        return new AiReply(First(candidate?["content"]?["parts"])?["text"]?.GetValue<string>(), truncated);
    }

    protected override AiFailure Classify(HttpStatusCode status, string body) =>
        status == HttpStatusCode.BadRequest && body.Contains("API_KEY_INVALID", StringComparison.Ordinal)
            ? AiFailure.InvalidKey
            : base.Classify(status, body);
}
