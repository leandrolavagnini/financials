using Financials.Domain.Common;

namespace Financials.Domain.Budgets;

public sealed class ExpenseCategory : BasicEntity, IGroupOwned
{
    public const int NameMaxLength = 60;

    public static readonly IReadOnlyList<string> DefaultNames =
        ["Moradia", "Alimentação", "Transporte", "Saúde", "Educação", "Lazer", "Outros"];

    public Guid GroupId { get; set; }

    public string Name { get; private set; } = string.Empty;

    public string NormalizedName { get; private set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    public static ExpenseCategory Create(string name)
    {
        var category = new ExpenseCategory();
        category.Rename(name);
        return category;
    }

    public static IEnumerable<ExpenseCategory> CreateDefaults(Guid groupId) =>
        DefaultNames.Select(name =>
        {
            var category = Create(name);
            category.GroupId = groupId;
            return category;
        });

    public static string Normalize(string name) => name.Trim().ToUpperInvariant();

    public void Rename(string name)
    {
        Name = name.Trim();
        NormalizedName = Normalize(name);
    }
}
