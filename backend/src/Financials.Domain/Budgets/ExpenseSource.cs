using System.Text.Json.Serialization;

namespace Financials.Domain.Budgets;

[JsonConverter(typeof(JsonStringEnumConverter<ExpenseSource>))]
public enum ExpenseSource
{
    Manual = 0,
    Import = 1
}
