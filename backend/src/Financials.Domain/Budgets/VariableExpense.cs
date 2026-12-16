using Financials.Domain.Common;

namespace Financials.Domain.Budgets;

public sealed class VariableExpense : BasicEntity, IGroupOwned
{
    public const int DescriptionMaxLength = 200;

    public const int ImportKeyLength = 64;

    public const int MaxInstallments = 48;

    public Guid GroupId { get; set; }

    public required string Description { get; set; }

    public required decimal Value { get; set; }

    public required DateOnly Date { get; set; }

    public required Guid CategoryId { get; set; }

    public ExpenseSource Source { get; set; } = ExpenseSource.Manual;

    public string? ImportKey { get; set; }

    public Guid? InstallmentGroupId { get; set; }

    public int? InstallmentNumber { get; set; }

    public int? InstallmentCount { get; set; }

    public static IReadOnlyList<VariableExpense> Split(
        string description,
        decimal total,
        DateOnly firstDate,
        Guid categoryId,
        int installments)
    {
        var groupId = Guid.CreateVersion7();
        var share = Math.Floor(total * 100 / installments) / 100;

        return Enumerable.Range(0, installments)
            .Select(index => new VariableExpense
            {
                Description = description,
                Value = index == 0 ? total - share * (installments - 1) : share,
                Date = firstDate.AddMonths(index),
                CategoryId = categoryId,
                InstallmentGroupId = groupId,
                InstallmentNumber = index + 1,
                InstallmentCount = installments
            })
            .ToList();
    }
}
