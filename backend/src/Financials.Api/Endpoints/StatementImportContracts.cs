using System.ComponentModel.DataAnnotations;
using Financials.Domain.Budgets;

namespace Financials.Api.Endpoints;

public sealed record ConfirmImportRequest
{
    [Required, MinLength(1), MaxLength(1000)]
    public required List<ConfirmedEntryRequest> Entries { get; init; }
}

public sealed record ConfirmedEntryRequest
{
    [Required, MaxLength(VariableExpense.DescriptionMaxLength)]
    public required string Description { get; init; }

    [Range(typeof(decimal), BudgetLimits.MinimumAmount, BudgetLimits.MaximumAmount, ParseLimitsInInvariantCulture = true)]
    public required decimal Value { get; init; }

    public required DateOnly Date { get; init; }

    public required Guid CategoryId { get; init; }
}

public sealed record ConfirmImportResponse(int Created);
