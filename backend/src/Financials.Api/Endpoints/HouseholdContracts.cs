using System.ComponentModel.DataAnnotations;

namespace Financials.Api.Endpoints;

public sealed record AddMemberRequest
{
    [Required, EmailAddress, MaxLength(256)]
    public required string Email { get; init; }
}
