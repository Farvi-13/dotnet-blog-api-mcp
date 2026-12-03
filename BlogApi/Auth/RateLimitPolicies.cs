namespace BlogApi.Auth;

// Назви політик rate limiter, налаштованих у Program.cs
public static class RateLimitPolicies
{
    // 10 запитів за хвилину з однієї IP-адреси на /api/auth/login і /register
    public const string Auth = "auth";
}