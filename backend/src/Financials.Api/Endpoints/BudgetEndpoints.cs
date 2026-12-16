using Financials.Application.Budgets;
using Financials.Domain.Budgets;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Financials.Api.Endpoints;

public static class BudgetEndpoints
{
    public static void MapBudget(this IEndpointRouteBuilder app)
    {
        MapCategories(app);
        MapIncomes(app);
        MapFixedExpenses(app);
        MapInvestmentRates(app);
        MapVariableExpenses(app);
        MapSummary(app);
    }

    private static void MapCategories(IEndpointRouteBuilder app)
    {
        var group = Protected(app, "/api/categories", "Expense categories");

        group.MapGet("/", async (ICategoryService service, CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.ListAsync(cancellationToken)))
            .WithName("ListCategories")
            .WithSummary("Lists the expense categories of the group");

        group.MapPost("/", async (CreateCategoryRequest request, ICategoryService service, CancellationToken cancellationToken) =>
                Created(await service.CreateAsync(request.Name, cancellationToken)))
            .WithName("CreateCategory")
            .WithSummary("Creates an expense category");

        group.MapPut("/{id:guid}", async (Guid id, UpdateCategoryRequest request, ICategoryService service, CancellationToken cancellationToken) =>
                Ok(await service.UpdateAsync(id, request.Name, request.IsActive, cancellationToken)))
            .WithName("UpdateCategory")
            .WithSummary("Renames, deactivates or reactivates a category");
    }

    private static void MapIncomes(IEndpointRouteBuilder app)
    {
        var group = Protected(app, "/api/incomes", "Incomes");

        group.MapPost("/", async (CreateIncomeRequest request, IRecurringItemService service, CancellationToken cancellationToken) =>
                Created(await service.CreateAsync(
                    new(RecurringItemKind.Income, request.Name, null, request.Value, request.Month),
                    cancellationToken)))
            .WithName("CreateIncome")
            .WithSummary("Registers a recurring income");

        MapItemOperations(group, RecurringItemKind.Income, "Income");
    }

    private static void MapFixedExpenses(IEndpointRouteBuilder app)
    {
        var group = Protected(app, "/api/fixed-expenses", "Fixed expenses");

        group.MapPost("/", async (CreateFixedExpenseRequest request, IRecurringItemService service, CancellationToken cancellationToken) =>
                Created(await service.CreateAsync(
                    new(RecurringItemKind.FixedExpense, request.Name, request.CategoryId, request.Value, request.Month),
                    cancellationToken)))
            .WithName("CreateFixedExpense")
            .WithSummary("Registers a fixed expense");

        group.MapPut("/{id:guid}/category", async (Guid id, SetCategoryRequest request, IRecurringItemService service, CancellationToken cancellationToken) =>
                Ok(await service.SetCategoryAsync(id, request.CategoryId, cancellationToken)))
            .WithName("SetFixedExpenseCategory")
            .WithSummary("Changes the category for every month");

        MapItemOperations(group, RecurringItemKind.FixedExpense, "FixedExpense");
    }

    private static void MapItemOperations(RouteGroupBuilder group, RecurringItemKind kind, string name)
    {
        group.MapGet("/", async (DateOnly month, IRecurringItemService service, CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.ListAsync(kind, month, cancellationToken)))
            .WithName($"List{name}s")
            .WithSummary("Lists the items with their history and the value in the given month");

        group.MapPut("/{id:guid}/amounts/{month}", async (Guid id, DateOnly month, SetAmountRequest request, IRecurringItemService service, CancellationToken cancellationToken) =>
                Ok(await service.SetAmountAsync(kind, id, month, request.Value, cancellationToken)))
            .WithName($"Set{name}Amount")
            .WithSummary("Sets the value that applies from a month on");

        group.MapPost("/{id:guid}/close", async (Guid id, CloseItemRequest request, IRecurringItemService service, CancellationToken cancellationToken) =>
                Ok(await service.CloseAsync(kind, id, request.Month, cancellationToken)))
            .WithName($"Close{name}")
            .WithSummary("Stops counting the item from a month on");
    }

    private static void MapInvestmentRates(IEndpointRouteBuilder app)
    {
        var group = Protected(app, "/api/investment-rates", "Investment target");

        group.MapGet("/", async (DateOnly month, IInvestmentRateService service, CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.GetAsync(month, cancellationToken)))
            .WithName("GetInvestmentRates")
            .WithSummary("Returns the history and the percentage in the given month");

        group.MapPut("/{month}", async (DateOnly month, SetInvestmentRateRequest request, IInvestmentRateService service, CancellationToken cancellationToken) =>
            {
                await service.SetAsync(month, request.Percentage, cancellationToken);
                return TypedResults.NoContent();
            })
            .WithName("SetInvestmentRate")
            .WithSummary("Sets the percentage of income that applies from a month on");
    }

    private static void MapVariableExpenses(IEndpointRouteBuilder app)
    {
        var group = Protected(app, "/api/variable-expenses", "Variable expenses");

        group.MapGet("/", async (DateOnly month, IVariableExpenseService service, CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.ListAsync(month, cancellationToken)))
            .WithName("ListVariableExpenses")
            .WithSummary("Lists the expenses of a month and their total");

        group.MapPost("/", async (CreateVariableExpenseRequest request, IVariableExpenseService service, CancellationToken cancellationToken) =>
                Created(await service.CreateAsync(
                    Data(request) with { Installments = request.Installments },
                    cancellationToken)))
            .WithName("CreateVariableExpense")
            .WithSummary("Registers a variable expense, optionally split into monthly installments");

        group.MapPut("/{id:guid}", async (Guid id, VariableExpenseRequest request, IVariableExpenseService service, CancellationToken cancellationToken) =>
                Ok(await service.UpdateAsync(id, Data(request), cancellationToken)))
            .WithName("UpdateVariableExpense")
            .WithSummary("Corrects a variable expense");

        group.MapDelete("/{id:guid}", async Task<Results<NoContent, ProblemHttpResult>> (Guid id, IVariableExpenseService service, CancellationToken cancellationToken, bool allInstallments = false) =>
                await service.DeleteAsync(id, allInstallments, cancellationToken)
                    ? TypedResults.NoContent()
                    : Problem(BudgetStatus.NotFound))
            .WithName("DeleteVariableExpense")
            .WithSummary("Removes a variable expense");
    }

    private static void MapSummary(IEndpointRouteBuilder app) =>
        Protected(app, "/api/summary", "Monthly summary")
            .MapGet("/", async (DateOnly month, ISummaryService service, CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.GetAsync(month, cancellationToken)))
            .WithName("GetMonthlySummary")
            .WithSummary("Returns the totals, category shares and investment target of a month");

    private static ExpenseData Data(VariableExpenseRequest request) =>
        new(request.Description, request.Value, request.Date, request.CategoryId);

    private static RouteGroupBuilder Protected(IEndpointRouteBuilder app, string prefix, string tag) =>
        app.MapGroup(prefix)
            .WithTags(tag)
            .RequireAuthorization()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized);

    private static Results<Ok<T>, ProblemHttpResult> Ok<T>(BudgetResult<T> result) =>
        result.Status == BudgetStatus.Success ? TypedResults.Ok(result.Value!) : Problem(result.Status);

    private static Results<Created<T>, ProblemHttpResult> Created<T>(BudgetResult<T> result) =>
        result.Status == BudgetStatus.Success
            ? TypedResults.Created((string?)null, result.Value)
            : Problem(result.Status);

    private static ProblemHttpResult Problem(BudgetStatus status)
    {
        var (code, detail) = status switch
        {
            BudgetStatus.NotFound => (StatusCodes.Status404NotFound, "The record was not found."),
            BudgetStatus.DuplicateName => (StatusCodes.Status409Conflict, "The name is already in use."),
            BudgetStatus.ClosedItem => (StatusCodes.Status409Conflict, "The item is closed."),
            _ => (StatusCodes.Status422UnprocessableEntity, "The category is not available.")
        };

        return TypedResults.Problem(detail, statusCode: code);
    }
}
