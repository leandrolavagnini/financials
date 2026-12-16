using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Financials.Application.Ai;
using Financials.Domain.Ai;
using Microsoft.Extensions.Logging;

namespace Financials.Infrastructure.Ai;

public readonly record struct AiReply(string? Text, bool Truncated);

public abstract partial class AiClientBase(HttpClient httpClient, ILogger logger) : IAiClient
{
    public abstract AiProvider Provider { get; }

    public async Task<string> CompleteAsync(
        AiCredentials credentials,
        AiPrompt prompt,
        CancellationToken cancellationToken)
    {
        if (!ModelPattern().IsMatch(credentials.Model))
        {
            throw new AiProviderException(AiFailure.UnknownModel);
        }

        using var request = BuildRequest(credentials, prompt);
        request.Content = new StringContent(
            BuildBody(credentials, prompt).ToJsonString(),
            Encoding.UTF8,
            "application/json");

        HttpResponseMessage response;

        try
        {
            response = await httpClient.SendAsync(request, cancellationToken);
        }
        catch (HttpRequestException)
        {
            throw Fail(AiFailure.Unavailable, null);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw Fail(AiFailure.Unavailable, null);
        }

        using (response)
        {
            var body = await ReadBodyAsync(response, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                throw Fail(Classify(response.StatusCode, body), response.StatusCode);
            }

            try
            {
                var reply = Read(JsonNode.Parse(body), prompt);

                if (prompt.Schema is not null && (reply.Truncated || string.IsNullOrWhiteSpace(reply.Text)))
                {
                    throw Fail(AiFailure.Unexpected, response.StatusCode);
                }

                return reply.Text ?? string.Empty;
            }
            catch (Exception exception) when (exception is JsonException or InvalidOperationException or FormatException)
            {
                throw Fail(AiFailure.Unexpected, response.StatusCode);
            }
        }
    }

    protected abstract HttpRequestMessage BuildRequest(AiCredentials credentials, AiPrompt prompt);

    protected abstract JsonObject BuildBody(AiCredentials credentials, AiPrompt prompt);

    protected abstract AiReply Read(JsonNode? response, AiPrompt prompt);

    protected static JsonNode? First(JsonNode? array) =>
        array is JsonArray { Count: > 0 } items ? items[0] : null;

    protected virtual AiFailure Classify(HttpStatusCode status, string body) => status switch
    {
        HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => AiFailure.InvalidKey,
        HttpStatusCode.NotFound => AiFailure.UnknownModel,
        HttpStatusCode.TooManyRequests => AiFailure.RateLimited,
        >= HttpStatusCode.InternalServerError => AiFailure.Unavailable,
        _ => AiFailure.Unexpected
    };

    private static async Task<string> ReadBodyAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            return await response.Content.ReadAsStringAsync(cancellationToken);
        }
        catch (HttpRequestException)
        {
            return string.Empty;
        }
    }

    private AiProviderException Fail(AiFailure failure, HttpStatusCode? status)
    {
        logger.LogWarning(
            "AI provider {Provider} request failed: {Failure} (HTTP {Status})",
            Provider,
            failure,
            status is null ? "none" : (int)status);
        return new AiProviderException(failure);
    }

    [GeneratedRegex(AiSettings.ModelPattern)]
    private static partial Regex ModelPattern();
}
