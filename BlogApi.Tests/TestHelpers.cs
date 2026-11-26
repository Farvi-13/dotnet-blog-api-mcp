using System.Net.Http.Headers;
using System.Net.Http.Json;
using BlogApi.Dtos;

namespace BlogApi.Tests;

public static class TestHelpers
{
    // Реєструє користувача і додає його токен до всіх наступних запитів клієнта
    public static async Task AuthenticateAsync(this HttpClient client, string email = "test@example.com")
    {
        var request = new RegisterRequest { Email = email, Password = "TestPassword123" };
        var response = await client.PostAsJsonAsync("/api/auth/register", request);
        response.EnsureSuccessStatusCode();

        var auth = await response.Content.ReadFromJsonAsync<AuthResponse>();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", auth!.Token);
    }
}