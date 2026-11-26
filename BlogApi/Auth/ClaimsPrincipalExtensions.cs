using System.Security.Claims;

namespace BlogApi.Auth;

public static class ClaimsPrincipalExtensions
{
    public static int GetUserId(this ClaimsPrincipal user)
    {
        var sub = user.FindFirst("sub")?.Value
                  ?? throw new InvalidOperationException("Токен не містить claim 'sub'");

        return int.Parse(sub);
    }
}