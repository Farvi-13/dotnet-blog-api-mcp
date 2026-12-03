using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using BlogApi.Dtos;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Options;

namespace BlogApi.Tests;

public class AuthApiTests : IDisposable
{
    private readonly BlogApiFactory _factory;
    private readonly HttpClient _client;

    public AuthApiTests()
    {
        _factory = new BlogApiFactory();
        _client = _factory.CreateClient();
        _factory.EnsureDatabaseCreated();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    private static RegisterRequest NewRegisterRequest(string email = "user@example.com") =>
        new() { Email = email, DisplayName = "Користувач", Password = TestHelpers.TestPassword };

    [Fact]
    public async Task Register_Valid_ReturnsTokenThatWorksForMe()
    {
        // Act
        var response = await _client.PostAsJsonAsync("/api/auth/register", NewRegisterRequest());

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var auth = await response.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.False(string.IsNullOrEmpty(auth!.Token));
        Assert.True(auth.ExpiresAt > DateTime.UtcNow);

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
        var meResponse = await _client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.OK, meResponse.StatusCode);
    }

    [Fact]
    public async Task Register_DuplicateEmailDifferentCase_Returns409()
    {
        // Arrange
        await _client.PostAsJsonAsync("/api/auth/register", NewRegisterRequest("user@example.com"));

        // Act — той самий email, але з великими літерами і пробілами
        var response = await _client.PostAsJsonAsync("/api/auth/register", NewRegisterRequest("  USER@Example.com "));

        // Assert
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Register_MissingDisplayName_Returns400()
    {
        // Arrange
        var request = new { email = "user@example.com", password = TestHelpers.TestPassword };

        // Act
        var response = await _client.PostAsJsonAsync("/api/auth/register", request);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Register_ShortPassword_Returns400()
    {
        // Arrange
        var request = NewRegisterRequest() with { Password = "short" };

        // Act
        var response = await _client.PostAsJsonAsync("/api/auth/register", request);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Login_ValidCredentials_Returns200WithToken()
    {
        // Arrange
        await _client.PostAsJsonAsync("/api/auth/register", NewRegisterRequest());

        // Act
        var response = await _client.PostAsJsonAsync("/api/auth/login",
            new LoginRequest { Email = "User@Example.com", Password = TestHelpers.TestPassword });

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var auth = await response.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.False(string.IsNullOrEmpty(auth!.Token));
    }

    [Fact]
    public async Task Login_WrongPassword_Returns401()
    {
        // Arrange
        await _client.PostAsJsonAsync("/api/auth/register", NewRegisterRequest());

        // Act
        var response = await _client.PostAsJsonAsync("/api/auth/login",
            new LoginRequest { Email = "user@example.com", Password = "WrongPassword123" });

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Login_UnknownEmail_Returns401()
    {
        // Act
        var response = await _client.PostAsJsonAsync("/api/auth/login",
            new LoginRequest { Email = "nobody@example.com", Password = TestHelpers.TestPassword });

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Me_WithoutToken_Returns401()
    {
        // Act
        var response = await _client.GetAsync("/api/auth/me");

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Login_MoreThanLimit_Returns429()
    {
        // Arrange — ліміт 10 запитів за хвилину з однієї адреси
        var request = new LoginRequest { Email = "nobody@example.com", Password = TestHelpers.TestPassword };
        for (var i = 0; i < 10; i++)
        {
            var allowed = await _client.PostAsJsonAsync("/api/auth/login", request);
            Assert.Equal(HttpStatusCode.Unauthorized, allowed.StatusCode);
        }

        // Act
        var response = await _client.PostAsJsonAsync("/api/auth/login", request);

        // Assert
        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
    }

    [Fact]
    public async Task RateLimit_DoesNotApplyToOtherEndpoints()
    {
        // Arrange — вичерпуємо ліміт на auth
        var request = new LoginRequest { Email = "nobody@example.com", Password = TestHelpers.TestPassword };
        for (var i = 0; i < 11; i++)
            await _client.PostAsJsonAsync("/api/auth/login", request);

        // Act
        var response = await _client.GetAsync("/api/posts");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public void Startup_ShortJwtKey_Throws()
    {
        // Arrange — ключ коротший за 32 символи
        using var factory = _factory.WithWebHostBuilder(b => b.UseSetting("Jwt:Key", "too-short-key"));

        // Act + Assert — ValidateOnStart не дає застосунку запуститися
        var ex = Assert.Throws<OptionsValidationException>(() => factory.CreateClient());
        Assert.Contains("Key", ex.Message);
    }
}