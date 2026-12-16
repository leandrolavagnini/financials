using Financials.Domain.Ai;

namespace Financials.Application.Ai;

public interface IAiClient
{
    AiProvider Provider { get; }

    Task<string> CompleteAsync(AiCredentials credentials, AiPrompt prompt, CancellationToken cancellationToken);
}

public interface IAiSettingsService
{
    Task<AiSettingsView> GetAsync(CancellationToken cancellationToken);

    Task<AiSettingsResult<AiSettingsView>> SaveAsync(AiSettingsData data, CancellationToken cancellationToken);

    Task DeleteAsync(CancellationToken cancellationToken);

    Task<AiSettingsResult<AiTestOutcome>> TestAsync(AiSettingsData data, CancellationToken cancellationToken);
}
