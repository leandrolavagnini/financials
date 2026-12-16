using System.ComponentModel.DataAnnotations;
using Financials.Domain.Budgets;

namespace Financials.Api.Endpoints;

public static class BudgetLimits
{
    public const string MinimumAmount = "0.01";

    public const string MaximumAmount = "999999999999.99";
}

public sealed record CreateCategoryRequest
{
    [Required, MaxLength(ExpenseCategory.NameMaxLength)]
    public required string Name { get; init; }
}

public sealed record UpdateCategoryRequest
{
    [Required, MaxLength(ExpenseCategory.NameMaxLength)]
    public required string Name { get; init; }

    public required bool IsActive { get; init; }
}

public sealed record CreateIncomeRequest
{
    [Required, MaxLength(RecurringItem.NameMaxLength)]
    public required string Name { get; init; }

    [Range(typeof(decimal), BudgetLimits.MinimumAmount, BudgetLimits.MaximumAmount, ParseLimitsInInvariantCulture = true)]
    public required decimal Value { get; init; }

    public required DateOnly Month { get; init; }
}

public sealed record CreateFixedExpenseRequest
{
    [Required, MaxLength(RecurringItem.NameMaxLength)]
    public required string Name { get; init; }

    public required Guid CategoryId { get; init; }

    [Range(typeof(decimal), BudgetLimits.MinimumAmount, BudgetLimits.MaximumAmount, ParseLimitsInInvariantCulture = true)]
    public required decimal Value { get; init; }

    public required DateOnly Month { get; init; }
}

public sealed record SetAmountRequest
{
    [Range(typeof(decimal), BudgetLimits.MinimumAmount, BudgetLimits.MaximumAmount, ParseLimitsInInvariantCulture = true)]
    public required decimal Value { get; init; }
}

public sealed record SetCategoryRequest
{
    public required Guid CategoryId { get; init; }
}

public sealed record CloseItemRequest
{
    public required DateOnly Month { get; init; }
}

public record VariableExpenseRequest
{
    [Required, MaxLength(VariableExpense.DescriptionMaxLength)]
    public required string Description { get; init; }

    [Range(typeof(decimal), BudgetLimits.MinimumAmount, BudgetLimits.MaximumAmount, ParseLimitsInInvariantCulture = true)]
    public required decimal Value { get; init; }

    public required DateOnly Date { get; init; }

    public required Guid CategoryId { get; init; }
}

public sealed record CreateVariableExpenseRequest : VariableExpenseRequest, IValidatableObject
{
    [Range(2, VariableExpense.MaxInstallments)]
    public int? Installments { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Installments > 0 && Value < Installments * 0.01m)
        {
            yield return new("Each installment must be at least 0.01.", [nameof(Value)]);
        }
    }
}

public sealed record SetInvestmentRateRequest
{
    [Range(typeof(decimal), "0", "100", ParseLimitsInInvariantCulture = true)]
    public required decimal Percentage { get; init; }
}
