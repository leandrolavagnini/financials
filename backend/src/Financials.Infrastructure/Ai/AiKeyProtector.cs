using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;

namespace Financials.Infrastructure.Ai;

public sealed class AiKeyProtector(IDataProtectionProvider provider)
{
    private readonly IDataProtector protector = provider.CreateProtector("Financials.AiSettings.ApiKey.v1");

    public string Protect(string apiKey) => protector.Protect(apiKey);

    public string? Unprotect(string protectedKey)
    {
        try
        {
            return protector.Unprotect(protectedKey);
        }
        catch (CryptographicException)
        {
            return null;
        }
    }
}
