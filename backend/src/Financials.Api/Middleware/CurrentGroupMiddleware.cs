using Financials.Application.Abstractions;
using Financials.Infrastructure.Households;
using Financials.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;

namespace Financials.Api.Middleware;

public sealed class CurrentGroupMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(
        HttpContext httpContext,
        ICurrentUser currentUser,
        CurrentGroup currentGroup,
        ApplicationDbContext context)
    {
        var requiresUser = httpContext.GetEndpoint()?.Metadata.GetMetadata<IAuthorizeData>() is not null;

        if (requiresUser && currentUser.Id is { } userId)
        {
            currentGroup.Id = await context.Users
                .Where(user => user.Id == userId)
                .Select(user => (Guid?)user.GroupId)
                .SingleOrDefaultAsync(httpContext.RequestAborted);
        }

        await next(httpContext);
    }
}
