using System.Net;
using System.Text;
using System.Text.Json;
using BlogApi.Dtos;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace BlogApi.Tests;

public class McpToolsTests : IDisposable
{
    private readonly BlogApiFactory _factory;
    private readonly HttpClient _client;

    public McpToolsTests()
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

    // MCP-клієнт поверх HttpClient тестового сервера; токен уже має бути в заголовках http
    private static Task<McpClient> CreateMcpClientAsync(HttpClient http)
    {
        var transport = new HttpClientTransport(
            new HttpClientTransportOptions
            {
                Endpoint = new Uri(http.BaseAddress!, "/mcp"),
                TransportMode = HttpTransportMode.StreamableHttp
            },
            http,
            ownsHttpClient: false);

        return McpClient.CreateAsync(transport);
    }

    private static Task<CallToolResult> CallAsync(McpClient mcp, string tool, Dictionary<string, object?> args)
    {
        return mcp.CallToolAsync(tool, args).AsTask();
    }

    // Інструменти повертають JSON у першому текстовому блоці
    private static string GetText(CallToolResult result)
    {
        return Assert.IsType<TextContentBlock>(result.Content[0]).Text;
    }

    private static T Read<T>(CallToolResult result)
    {
        Assert.NotEqual(true, result.IsError);
        return JsonSerializer.Deserialize<T>(GetText(result), JsonSerializerOptions.Web)!;
    }

    private static async Task<PostResponse> CreatePostAsync(McpClient mcp, string title, string content)
    {
        var result = await CallAsync(mcp, "create_post", new() { ["title"] = title, ["content"] = content });
        return Read<PostResponse>(result);
    }

    [Fact]
    public async Task Mcp_WithoutToken_Returns401()
    {
        // Arrange
        var request = new HttpRequestMessage(HttpMethod.Post, "/mcp")
        {
            Content = new StringContent(
                """{"jsonrpc":"2.0","id":1,"method":"tools/list"}""", Encoding.UTF8, "application/json")
        };
        request.Headers.Accept.ParseAdd("application/json");
        request.Headers.Accept.ParseAdd("text/event-stream");

        // Act
        var response = await _client.SendAsync(request);

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ListTools_ReturnsExactlyFourPostTools()
    {
        await _client.AuthenticateAsync();
        await using var mcp = await CreateMcpClientAsync(_client);

        // Act
        var tools = await mcp.ListToolsAsync();

        // Assert
        Assert.Equal(
            new[] { "create_post", "get_post", "search_posts", "update_post" },
            tools.Select(t => t.Name).Order().ToArray());
    }

    [Fact]
    public async Task CreatePost_ThenGetPost_ReturnsSamePostWithoutComments()
    {
        await _client.AuthenticateAsync();
        await using var mcp = await CreateMcpClientAsync(_client);

        // Arrange
        var created = await CreatePostAsync(mcp, "Пост через MCP", "Текст поста");

        // Act
        var result = await CallAsync(mcp, "get_post", new() { ["id"] = created.Id });

        // Assert
        var post = Read<PostResponse>(result);
        Assert.Equal(created.Id, post.Id);
        Assert.Equal("Пост через MCP", post.Title);
        Assert.Equal("Текст поста", post.Content);
        Assert.Equal(created.AuthorId, post.AuthorId);
        Assert.DoesNotContain("comments", GetText(result), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task SearchPosts_FindsByTitleAndContent_RespectsLimit()
    {
        await _client.AuthenticateAsync();
        await using var mcp = await CreateMcpClientAsync(_client);

        // Arrange
        var byTitle = await CreatePostAsync(mcp, "Шукане слово в заголовку", "Текст");
        var byContent = await CreatePostAsync(mcp, "Звичайний заголовок", "Шукане слово в тексті");
        await CreatePostAsync(mcp, "Інший пост", "Нічого спільного");

        // Act
        var all = Read<List<PostSummaryResponse>>(
            await CallAsync(mcp, "search_posts", new() { ["query"] = "Шукане" }));
        var limited = Read<List<PostSummaryResponse>>(
            await CallAsync(mcp, "search_posts", new() { ["query"] = "Шукане", ["limit"] = 1 }));

        // Assert
        Assert.Equal(
            new[] { byTitle.Id, byContent.Id }.Order(),
            all.Select(p => p.Id).Order());
        Assert.Single(limited);
    }

    [Fact]
    public async Task GetPost_NotFound_ReturnsError()
    {
        await _client.AuthenticateAsync();
        await using var mcp = await CreateMcpClientAsync(_client);

        // Act
        var result = await CallAsync(mcp, "get_post", new() { ["id"] = 999 });

        // Assert
        Assert.True(result.IsError);
        Assert.Contains("Post not found.", GetText(result));
    }

    [Fact]
    public async Task UpdatePost_ByAuthor_UpdatesPost()
    {
        await _client.AuthenticateAsync();
        await using var mcp = await CreateMcpClientAsync(_client);

        // Arrange
        var created = await CreatePostAsync(mcp, "Старий заголовок", "Старий текст");

        // Act
        var result = await CallAsync(mcp, "update_post", new()
        {
            ["id"] = created.Id, ["title"] = "Новий заголовок", ["content"] = "Новий текст"
        });

        // Assert
        Assert.NotEqual(true, result.IsError);
        var post = Read<PostResponse>(await CallAsync(mcp, "get_post", new() { ["id"] = created.Id }));
        Assert.Equal("Новий заголовок", post.Title);
        Assert.Equal("Новий текст", post.Content);
    }

    [Fact]
    public async Task UpdatePost_ByOtherUser_ReturnsErrorAndDoesNotChange()
    {
        // Arrange — пост створює перший користувач
        await _client.AuthenticateAsync("author@example.com");
        await using var authorMcp = await CreateMcpClientAsync(_client);
        var created = await CreatePostAsync(authorMcp, "Пост автора", "Текст автора");

        using var otherClient = _factory.CreateClient();
        await otherClient.AuthenticateAsync("other@example.com");
        await using var otherMcp = await CreateMcpClientAsync(otherClient);

        // Act
        var result = await CallAsync(otherMcp, "update_post", new()
        {
            ["id"] = created.Id, ["title"] = "Зламано!", ["content"] = "Хе-хе"
        });

        // Assert
        Assert.True(result.IsError);
        Assert.Contains("Only the author can update this post.", GetText(result));

        var post = Read<PostResponse>(await CallAsync(authorMcp, "get_post", new() { ["id"] = created.Id }));
        Assert.Equal("Пост автора", post.Title);
    }

    [Fact]
    public async Task CreatePost_TitleTooShort_ReturnsValidationError()
    {
        await _client.AuthenticateAsync();
        await using var mcp = await CreateMcpClientAsync(_client);

        // Act
        var result = await CallAsync(mcp, "create_post", new() { ["title"] = "Ab", ["content"] = "Текст" });

        // Assert
        Assert.True(result.IsError);
        Assert.Contains("Validation failed", GetText(result));
    }
}
