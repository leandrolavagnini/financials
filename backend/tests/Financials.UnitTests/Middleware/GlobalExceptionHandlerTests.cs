using System.Text.Json;
using Financials.Api.Middleware;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace Financials.UnitTests.Middleware;

public sealed class GlobalExceptionHandlerTests
{
    [Fact]
    public async Task Should_ReturnProblemWithoutDetails_When_ExceptionIsUnexpected()
    {
        var (statusCode, body) = await HandleAsync(new InvalidOperationException("secret internal detail"));

        statusCode.ShouldBe(StatusCodes.Status500InternalServerError);
        body.ShouldNotContain("secret internal detail");
        JsonDocument.Parse(body).RootElement.GetProperty("status").GetInt32().ShouldBe(500);
    }

    [Fact]
    public async Task Should_KeepClientStatus_When_RequestIsMalformed()
    {
        var (statusCode, _) = await HandleAsync(new BadHttpRequestException("broken body"));

        statusCode.ShouldBe(StatusCodes.Status400BadRequest);
    }

    private static async Task<(int StatusCode, string Body)> HandleAsync(Exception exception)
    {
        await using var provider = new ServiceCollection().AddLogging().AddProblemDetails().BuildServiceProvider();
        var httpContext = new DefaultHttpContext { RequestServices = provider };
        using var body = new MemoryStream();
        httpContext.Response.Body = body;

        var handler = new GlobalExceptionHandler(
            provider.GetRequiredService<IProblemDetailsService>(),
            NullLogger<GlobalExceptionHandler>.Instance);

        (await handler.TryHandleAsync(httpContext, exception, CancellationToken.None)).ShouldBeTrue();

        return (httpContext.Response.StatusCode, System.Text.Encoding.UTF8.GetString(body.ToArray()));
    }
}
