namespace Financials.Infrastructure.Ai;

public sealed class AiProvidersOptions
{
    public const string SectionName = "AiProviders";

    public ProviderOptions Anthropic { get; init; } = new()
    {
        BaseUrl = "https://api.anthropic.com",
        DefaultModel = "claude-sonnet-5-5"
    };

    public ProviderOptions OpenAi { get; init; } = new()
    {
        BaseUrl = "https://api.openai.com",
        DefaultModel = "gpt-5-mini"
    };

    public ProviderOptions Gemini { get; init; } = new()
    {
        BaseUrl = "https://generativelanguage.googleapis.com",
        DefaultModel = "gemini-2.5-flash"
    };

    public int TestTimeoutSeconds { get; init; } = 15;

    public sealed class ProviderOptions
    {
        public string BaseUrl { get; set; } = string.Empty;

        public string DefaultModel { get; set; } = string.Empty;
    }
}
