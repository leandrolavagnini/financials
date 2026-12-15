using Financials.Infrastructure.Authentication;
using Microsoft.Extensions.Options;

namespace Financials.Api.Authentication;

public sealed class RefreshCookieOptions
{
    public const string SectionName = "Auth:RefreshCookie";

    public bool Secure { get; init; } = true;
}

public sealed class RefreshCookie(IOptions<RefreshCookieOptions> options, IOptions<JwtOptions> jwtOptions)
{
    public const string Name = "refresh_token";
    public const string Path = "/api/auth";

    public string? Read(HttpRequest request) => request.Cookies[Name];

    public void Append(HttpResponse response, string refreshToken)
    {
        var cookie = CreateOptions();
        cookie.MaxAge = TimeSpan.FromDays(jwtOptions.Value.RefreshTokenDays);
        response.Cookies.Append(Name, refreshToken, cookie);
    }

    public void Delete(HttpResponse response) => response.Cookies.Delete(Name, CreateOptions());

    private CookieOptions CreateOptions() => new()
    {
        HttpOnly = true,
        SameSite = SameSiteMode.Strict,
        Secure = options.Value.Secure,
        Path = Path,
        IsEssential = true
    };
}
