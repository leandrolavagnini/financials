using Financials.Domain.Common;

namespace Financials.Domain.Ai;

public sealed class AiSettings : BasicEntity, IGroupOwned
{
    public const int ModelMaxLength = 100;

    public const int KeyMinLength = 8;

    public const int KeyMaxLength = 512;

    public const int KeySuffixLength = 4;

    public const string ModelPattern = "^[A-Za-z0-9._-]{1,100}$";

    public Guid GroupId { get; set; }

    public required AiProvider Provider { get; set; }

    public required string Model { get; set; }

    public required string EncryptedKey { get; set; }

    public required string KeySuffix { get; set; }

    public static string SuffixOf(string apiKey) => apiKey[^KeySuffixLength..];
}
