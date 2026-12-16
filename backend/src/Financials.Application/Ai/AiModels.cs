using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Financials.Domain.Ai;

namespace Financials.Application.Ai;

[JsonConverter(typeof(JsonStringEnumConverter<AiFailure>))]
public enum AiFailure
{
    InvalidKey,
    UnknownModel,
    RateLimited,
    Unavailable,
    Unexpected
}

public sealed class AiProviderException(AiFailure failure) : Exception("The AI provider request failed.")
{
    public AiFailure Failure { get; } = failure;
}

public sealed record AiCredentials(string Model, string ApiKey);

public sealed record AiDocument(byte[] Content, string MediaType);

public sealed record AiJsonSchema(string Name, JsonObject Schema);

public sealed record AiPrompt(
    string System,
    string User,
    int MaxOutputTokens,
    AiDocument? Document = null,
    AiJsonSchema? Schema = null);

public sealed record ProviderDefault(AiProvider Provider, string Model);

public sealed record AiSettingsView(
    bool Configured,
    bool KeyUnreadable,
    AiProvider? Provider,
    string? Model,
    string? KeySuffix,
    IReadOnlyList<ProviderDefault> Defaults);

public sealed record AiSettingsData(AiProvider Provider, string Model, string? ApiKey);

public enum AiSettingsStatus
{
    Success,
    MissingKey
}

public sealed record AiSettingsResult<T>(AiSettingsStatus Status, T? Value = default);

public sealed record AiTestOutcome(bool Success, AiFailure? Failure);
