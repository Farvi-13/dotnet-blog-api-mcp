using System.Net.Http.Headers;
using System.Net.Http.Json;
using BlogApi.Dtos;

namespace BlogApi.Tests;

public static class TestHelpers
{
    public const string TestPassword = "TestPassword123";

    // Реєструє користувача і додає його токен до всіх наступних запитів клієнта.
    // Повторний виклик з іншим email перемикає клієнта на іншого користувача.
    public static async Task AuthenticateAsync(
        this HttpClient client,
        string email = "test@example.com",
        string displayName = "Test User")
    {
        var request = new RegisterRequest { Email = email, DisplayName = displayName, Password = TestPassword };
        var response = await client.PostAsJsonAsync("/api/auth/register", request);
        response.EnsureSuccessStatusCode();

        var auth = await response.Content.ReadFromJsonAsync<AuthResponse>();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", auth!.Token);
    }
}