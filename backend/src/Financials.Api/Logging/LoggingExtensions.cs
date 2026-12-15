using System.Globalization;
using Serilog;
using Serilog.Debugging;
using Serilog.Formatting.Compact;
using Serilog.Sinks.PostgreSQL.ColumnWriters;

namespace Financials.Api.Logging;

public static class LoggingExtensions
{
    public static IServiceCollection AddApplicationLogging(this IServiceCollection services, IConfiguration configuration)
    {
        SelfLog.Enable(message => Console.Error.WriteLine(message));

        var sinks = configuration.GetSection(LogSinkOptions.SectionName).Get<LogSinkOptions>() ?? new LogSinkOptions();

        return services.AddSerilog(logger =>
        {
            logger.ReadFrom.Configuration(configuration).Enrich.FromLogContext();

            if (sinks.Console.Enabled)
            {
                logger.WriteTo.Console(new RenderedCompactJsonFormatter());
            }

            if (sinks.File.Enabled)
            {
                logger.WriteTo.File(
                    new RenderedCompactJsonFormatter(),
                    sinks.File.Path,
                    rollingInterval: RollingInterval.Day);
            }

            if (sinks.Database.Enabled)
            {
                logger.WriteTo.PostgreSQL(
                    configuration.GetConnectionString("Database")!,
                    sinks.Database.TableName,
                    columnOptions: (IDictionary<string, ColumnWriterBase>?)null,
                    needAutoCreateTable: true,
                    formatProvider: CultureInfo.InvariantCulture);
            }

            if (sinks.Seq.Enabled)
            {
                logger.WriteTo.Seq(sinks.Seq.Url, formatProvider: CultureInfo.InvariantCulture);
            }
        });
    }

    public static void UseApplicationRequestLogging(this WebApplication app)
    {
        app.UseSerilogRequestLogging(options => options.EnrichDiagnosticContext = (diagnostics, httpContext) =>
        {
            diagnostics.Set("CorrelationId", httpContext.TraceIdentifier);

            if (httpContext.User.FindFirst("sub")?.Value is { } userId)
            {
                diagnostics.Set("UserId", userId);
            }
        });
    }
}
