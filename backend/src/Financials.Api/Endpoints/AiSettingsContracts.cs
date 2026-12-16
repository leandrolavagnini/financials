using System.ComponentModel.DataAnnotations;
using Financials.Domain.Ai;

namespace Financials.Api.Endpoints;

public sealed record AiSettingsRequest
{
    [EnumDataType(typeof(AiProvider))]
    public required AiProvider Provider { get; init; }

    [Required, MaxLength(AiSettings.ModelMaxLength), RegularExpression(AiSettings.ModelPattern)]
    public required string Model { get; init; }

    [MinLength(AiSettings.KeyMinLength), MaxLength(AiSettings.KeyMaxLength)]
    public string? ApiKey { get; init; }
}
