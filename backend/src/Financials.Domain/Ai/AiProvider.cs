using System.Text.Json.Serialization;

namespace Financials.Domain.Ai;

[JsonConverter(typeof(JsonStringEnumConverter<AiProvider>))]
public enum AiProvider
{
    Anthropic = 1,
    OpenAi = 2,
    Gemini = 3
}
