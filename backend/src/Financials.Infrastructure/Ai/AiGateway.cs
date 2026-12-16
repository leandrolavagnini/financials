using Financials.Application.Ai;
using Financials.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Financials.Infrastructure.Ai;

public sealed class AiGateway(
    ApplicationDbContext context,
    AiKeyProtector protector,
    IEnumerable<IAiClient> clients) : IAiGateway
{
    public async Task<bool> IsConfiguredAsync(CancellationToken cancellationToken) =>
        await FindAsync(cancellationToken) is not null;

    public async Task<string> CompleteAsync(AiPrompt prompt, CancellationToken cancellationToken)
    {
        var (provider, credentials) = await FindAsync(cancellationToken) ?? throw new AiNotConfiguredException();
        var client = clients.Single(candidate => candidate.Provider == provider);
        return await client.CompleteAsync(credentials, prompt, cancellationToken);
    }

    private async Task<(Domain.Ai.AiProvider Provider, AiCredentials Credentials)?> FindAsync(
        CancellationToken cancellationToken)
    {
        var settings = await context.AiSettings.AsNoTracking().SingleOrDefaultAsync(cancellationToken);
        var key = settings is null ? null : protector.Unprotect(settings.EncryptedKey);
        return settings is null || key is null ? null : (settings.Provider, new AiCredentials(settings.Model, key));
    }
}
