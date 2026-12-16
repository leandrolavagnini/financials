using System.Text;
using Financials.Application.Abstractions;
using Financials.Application.Ai;
using Financials.Application.Authentication;
using Financials.Application.Budgets;
using Financials.Application.Households;
using Financials.Application.Imports;
using Financials.Infrastructure.Ai;
using Financials.Infrastructure.Auditing;
using Financials.Infrastructure.Authentication;
using Financials.Infrastructure.Budgets;
using Financials.Infrastructure.Households;
using Financials.Infrastructure.Identity;
using Financials.Infrastructure.Imports;
using Financials.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Financials.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Database");

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("The configuration value 'ConnectionStrings:Database' is required.");
        }

        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<AuditingInterceptor>();
        services.AddScoped<CurrentGroup>();
        services.AddScoped<ICurrentGroup>(provider => provider.GetRequiredService<CurrentGroup>());
        services.AddScoped<GroupOwnershipInterceptor>();
        services.AddDbContext<ApplicationDbContext>((provider, options) => options
            .UseNpgsql(connectionString)
            .AddInterceptors(
                provider.GetRequiredService<GroupOwnershipInterceptor>(),
                provider.GetRequiredService<AuditingInterceptor>()));

        services.AddIdentityCore<ApplicationUser>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<ApplicationDbContext>();

        services.AddScoped<IAuthenticationService, AuthenticationService>();
        services.AddScoped<IHouseholdService, HouseholdService>();
        services.AddScoped<ICategoryService, CategoryService>();
        services.AddScoped<IRecurringItemService, RecurringItemService>();
        services.AddScoped<IInvestmentRateService, InvestmentRateService>();
        services.AddScoped<IVariableExpenseService, VariableExpenseService>();
        services.AddScoped<ISummaryService, SummaryService>();
        services.AddAiSettings(configuration);
        services.AddJwtAuthentication(configuration);

        return services;
    }

    private static void AddAiSettings(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<AiProvidersOptions>(configuration.GetSection(AiProvidersOptions.SectionName));

        var dataProtection = services.AddDataProtection().SetApplicationName("Financials");
        var keysPath = configuration["DataProtection:KeysPath"];

        if (!string.IsNullOrWhiteSpace(keysPath))
        {
            dataProtection.PersistKeysToFileSystem(new DirectoryInfo(keysPath));
        }

        services.AddSingleton<AiKeyProtector>();
        services.AddScoped<IAiSettingsService, AiSettingsService>();
        services.AddScoped<IAiGateway, AiGateway>();
        services.AddScoped<CsvColumnMapper>();
        services.AddScoped<PdfStatementReader>();
        services.AddScoped<StatementClassifier>();
        services.AddScoped<IStatementImportService, StatementImportService>();
        services.AddAiClient<AnthropicClient>(options => options.Anthropic.BaseUrl);
        services.AddAiClient<OpenAiClient>(options => options.OpenAi.BaseUrl);
        services.AddAiClient<GeminiClient>(options => options.Gemini.BaseUrl);
    }

    private static void AddAiClient<TClient>(
        this IServiceCollection services,
        Func<AiProvidersOptions, string> baseUrl)
        where TClient : AiClientBase
    {
        services.AddHttpClient<TClient>((provider, client) =>
        {
            var url = baseUrl(provider.GetRequiredService<IOptions<AiProvidersOptions>>().Value);
            client.BaseAddress = new Uri(url.TrimEnd('/') + "/");
            client.Timeout = TimeSpan.FromMinutes(5);
        });
        services.AddTransient<IAiClient>(provider => provider.GetRequiredService<TClient>());
    }

    private static void AddJwtAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .ValidateDataAnnotations()
            .Validate(
                options => Encoding.UTF8.GetByteCount(options.SigningKey) >= JwtOptions.MinimumSigningKeyLength,
                $"The configuration value 'Jwt:SigningKey' is required and must have at least {JwtOptions.MinimumSigningKeyLength} bytes.")
            .ValidateOnStart();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();

        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearer, jwt) =>
            {
                bearer.MapInboundClaims = false;
                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = jwt.Value.Issuer,
                    ValidAudience = jwt.Value.Audience,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Value.SigningKey)),
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = "sub",
                    RoleClaimType = "role"
                };
            });

        services.AddAuthorization();
    }
}
