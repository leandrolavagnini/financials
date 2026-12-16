using Financials.Api.Authentication;
using Financials.Api.Endpoints;
using Financials.Api.Logging;
using Financials.Api.Middleware;
using Financials.Api.OpenApi;
using Financials.Application.Abstractions;
using Financials.Infrastructure;
using Financials.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddApplicationLogging(builder.Configuration);
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, HttpContextCurrentUser>();
builder.Services.AddOptions<RefreshCookieOptions>()
    .Bind(builder.Configuration.GetSection(RefreshCookieOptions.SectionName));
builder.Services.AddSingleton<RefreshCookie>();
builder.Services.AddValidation();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddApiDocumentation();
builder.Services.AddHealthChecks().AddDbContextCheck<ApplicationDbContext>();

var app = builder.Build();

app.UseApplicationRequestLogging();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseAuthentication();
app.UseMiddleware<CurrentGroupMiddleware>();
app.UseAuthorization();
app.UseApiDocumentation();
app.MapHealthChecks("/health");
app.MapAuthentication();
app.MapHousehold();
app.MapBudget();
app.MapAiSettings();
app.MapStatementImports();

if (app.Configuration.GetValue<bool>("Database:ApplyMigrationsOnStartup"))
{
    await using var scope = app.Services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.MigrateAsync();
}

await app.RunAsync();
