using Financials.Application.Ai;
using Financials.Domain.Ai;
using Financials.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Financials.Infrastructure.Ai;

public sealed class AiSettingsService(
    ApplicationDbContext context,
    AiKeyProtector protector,
    IEnumerable<IAiClient> clients,
    IOptions<AiProvidersOptions> options,
    ILogger<AiSettingsService> logger) : IAiSettingsService
{
    private const int TestMaxOutputTokens = 64;

    private const string TestSystem = "You are a connectivity check. Reply with the single word: ok.";

    private const string TestUser = "ping";

    public async Task<AiSettingsView> GetAsync(CancellationToken cancellationToken)
    {
        var settings = await FindAsync(cancellationToken);

        if (settings is null)
        {
            return Describe(null, readable: false);
        }

        return Describe(settings, protector.Unprotect(settings.EncryptedKey) is not null);
    }

    public async Task<AiSettingsResult<AiSettingsView>> SaveAsync(AiSettingsData data, CancellationToken cancellationToken)
    {
        var settings = await FindAsync(cancellationToken);
        var apiKey = NormalizeKey(data.ApiKey);

        if (apiKey is null)
        {
            if (settings is null || protector.Unprotect(settings.EncryptedKey) is null)
            {
                return new(AiSettingsStatus.MissingKey);
            }

            settings.Provider = data.Provider;
            settings.Model = data.Model.Trim();
        }
        else if (settings is null)
        {
            settings = new AiSettings
            {
                Provider = data.Provider,
                Model = data.Model.Trim(),
                EncryptedKey = protector.Protect(apiKey),
                KeySuffix = AiSettings.SuffixOf(apiKey)
            };
            context.AiSettings.Add(settings);
        }
        else
        {
            settings.Provider = data.Provider;
            settings.Model = data.Model.Trim();
            settings.EncryptedKey = protector.Protect(apiKey);
            settings.KeySuffix = AiSettings.SuffixOf(apiKey);
        }

        await context.SaveChangesAsync(cancellationToken);
        return new(AiSettingsStatus.Success, Describe(settings, readable: true));
    }

    public async Task DeleteAsync(CancellationToken cancellationToken)
    {
        var settings = await FindAsync(cancellationToken);

        if (settings is null)
        {
            return;
        }

        context.AiSettings.Remove(settings);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task<AiSettingsResult<AiTestOutcome>> TestAsync(AiSettingsData data, CancellationToken cancellationToken)
    {
        var apiKey = NormalizeKey(data.ApiKey) ?? await SavedKeyAsync(data.Provider, cancellationToken);

        if (apiKey is null)
        {
            return new(AiSettingsStatus.MissingKey);
        }

        var client = clients.Single(candidate => candidate.Provider == data.Provider);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(options.Value.TestTimeoutSeconds));

        try
        {
            await client.CompleteAsync(
                new AiCredentials(data.Model.Trim(), apiKey),
                new AiPrompt(TestSystem, TestUser, TestMaxOutputTokens),
                timeout.Token);
            return new(AiSettingsStatus.Success, new AiTestOutcome(true, null));
        }
        catch (AiProviderException exception)
        {
            return new(AiSettingsStatus.Success, new AiTestOutcome(false, exception.Failure));
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("AI provider {Provider} test timed out", data.Provider);
            return new(AiSettingsStatus.Success, new AiTestOutcome(false, AiFailure.Unavailable));
        }
    }

    private async Task<string?> SavedKeyAsync(AiProvider provider, CancellationToken cancellationToken)
    {
        var settings = await FindAsync(cancellationToken);
        return settings is not null && settings.Provider == provider ? protector.Unprotect(settings.EncryptedKey) : null;
    }

    private AiSettingsView Describe(AiSettings? settings, bool readable)
    {
        var defaults = new List<ProviderDefault>
        {
            new(AiProvider.Anthropic, options.Value.Anthropic.DefaultModel),
            new(AiProvider.OpenAi, options.Value.OpenAi.DefaultModel),
            new(AiProvider.Gemini, options.Value.Gemini.DefaultModel)
        };

        return settings is null
            ? new AiSettingsView(false, false, null, null, null, defaults)
            : new AiSettingsView(
                readable,
                !readable,
                settings.Provider,
                settings.Model,
                readable ? settings.KeySuffix : null,
                defaults);
    }

    private static string? NormalizeKey(string? apiKey) =>
        string.IsNullOrWhiteSpace(apiKey) ? null : apiKey.Trim();

    private Task<AiSettings?> FindAsync(CancellationToken cancellationToken) =>
        context.AiSettings.SingleOrDefaultAsync(cancellationToken);
}
