using System.Net;
using System.Net.Http.Json;
using BlogApi.Dtos;

namespace BlogApi.Tests;

public class PostsApiTests : IDisposable
{
    private readonly BlogApiFactory _factory;
    private readonly HttpClient _client;

    public PostsApiTests()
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

    [Fact]
    public async Task CreatePost_ValidRequest_Returns201WithLocation()
    {
        await _client.AuthenticateAsync();
        
        // Arrange
        var request = new CreatePostRequest { Title = "Інтеграційний тест", Content = "Текст" };

        // Act
        var response = await _client.PostAsJsonAsync("/api/posts", request);

        // Assert
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.NotNull(response.Headers.Location);

        var created = await response.Content.ReadFromJsonAsync<PostResponse>();
        Assert.NotNull(created);
        Assert.Equal("Інтеграційний тест", created.Title);
    }

    [Fact]
    public async Task CreatePost_EmptyTitle_Returns400()
    {
        await _client.AuthenticateAsync();
        
        // Arrange — анонімний об'єкт, щоб надіслати будь-який JSON
        var request = new { title = "", content = "Текст" };

        // Act
        var response = await _client.PostAsJsonAsync("/api/posts", request);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task GetPost_NonExistent_Returns404()
    {
        // Act
        var response = await _client.GetAsync("/api/posts/999");

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task CreateThenGet_ReturnsSamePost()
    {
        await _client.AuthenticateAsync();
        
        // Arrange
        var request = new CreatePostRequest { Title = "Пост для GET", Content = "Текст" };
        var createResponse = await _client.PostAsJsonAsync("/api/posts", request);

        // Act — йдемо за адресою із заголовка Location
        var getResponse = await _client.GetAsync(createResponse.Headers.Location);

        // Assert
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
        var post = await getResponse.Content.ReadFromJsonAsync<PostDetailsResponse>();
        Assert.NotNull(post);
        Assert.Equal("Пост для GET", post.Title);
        Assert.Empty(post.Comments);
    }

    // Створює пост від поточного користувача клієнта і повертає його
    private async Task<PostResponse> CreatePostAsync(string title = "Пост", string content = "Текст")
    {
        var response = await _client.PostAsJsonAsync("/api/posts",
            new CreatePostRequest { Title = title, Content = content });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<PostResponse>())!;
    }

    [Fact]
    public async Task CreatePost_WithoutToken_Returns401()
    {
        // Act
        var response = await _client.PostAsJsonAsync("/api/posts",
            new CreatePostRequest { Title = "Без токена", Content = "Текст" });

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task CreatePost_ContentTooLong_Returns400()
    {
        await _client.AuthenticateAsync();

        // Arrange — на один символ довше за ліміт
        var request = new { title = "Довгий пост", content = new string('а', 20001) };

        // Act
        var response = await _client.PostAsJsonAsync("/api/posts", request);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task CreatePost_ContentAtLimit_Returns201()
    {
        await _client.AuthenticateAsync();

        // Act
        var response = await _client.PostAsJsonAsync("/api/posts",
            new CreatePostRequest { Title = "Пост на межі", Content = new string('а', 20000) });

        // Assert
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task CreatePost_ReturnsAuthorNameAndNoUpdatedAt()
    {
        await _client.AuthenticateAsync(displayName: "Віталій");

        // Act
        var created = await CreatePostAsync();
        var all = await _client.GetFromJsonAsync<List<PostResponse>>("/api/posts");

        // Assert
        Assert.Equal("Віталій", created.AuthorName);
        Assert.Null(created.UpdatedAt);
        var listed = Assert.Single(all!);
        Assert.Equal("Віталій", listed.AuthorName);
    }

    [Fact]
    public async Task UpdatePost_ByAuthor_Returns204AndSetsUpdatedAt()
    {
        await _client.AuthenticateAsync();
        var post = await CreatePostAsync();

        // Act
        var response = await _client.PutAsJsonAsync($"/api/posts/{post.Id}",
            new UpdatePostRequest { Title = "Оновлений", Content = "Новий текст" });

        // Assert
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        var updated = await _client.GetFromJsonAsync<PostDetailsResponse>($"/api/posts/{post.Id}");
        Assert.NotNull(updated);
        Assert.Equal("Оновлений", updated.Title);
        Assert.Equal("Новий текст", updated.Content);
        Assert.NotNull(updated.UpdatedAt);
        Assert.True(updated.UpdatedAt >= updated.CreatedAt);
    }

    [Fact]
    public async Task UpdatePost_ByOtherUser_Returns403AndDoesNotChange()
    {
        await _client.AuthenticateAsync("author@example.com");
        var post = await CreatePostAsync("Оригінал");

        // Перемикаємося на іншого користувача
        await _client.AuthenticateAsync("other@example.com");

        // Act
        var response = await _client.PutAsJsonAsync($"/api/posts/{post.Id}",
            new UpdatePostRequest { Title = "Чужа правка", Content = "Текст" });

        // Assert
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);

        var unchanged = await _client.GetFromJsonAsync<PostDetailsResponse>($"/api/posts/{post.Id}");
        Assert.Equal("Оригінал", unchanged!.Title);
        Assert.Null(unchanged.UpdatedAt);
    }

    [Fact]
    public async Task UpdatePost_NonExistent_Returns404()
    {
        await _client.AuthenticateAsync();

        // Act
        var response = await _client.PutAsJsonAsync("/api/posts/999",
            new UpdatePostRequest { Title = "Заголовок", Content = "Текст" });

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task DeletePost_ByAuthor_Returns204ThenGetReturns404()
    {
        await _client.AuthenticateAsync();
        var post = await CreatePostAsync();

        // Act
        var response = await _client.DeleteAsync($"/api/posts/{post.Id}");

        // Assert
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var getResponse = await _client.GetAsync($"/api/posts/{post.Id}");
        Assert.Equal(HttpStatusCode.NotFound, getResponse.StatusCode);
    }

    [Fact]
    public async Task DeletePost_ByOtherUser_Returns403AndPostStillExists()
    {
        await _client.AuthenticateAsync("author@example.com");
        var post = await CreatePostAsync();
        await _client.AuthenticateAsync("other@example.com");

        // Act
        var response = await _client.DeleteAsync($"/api/posts/{post.Id}");

        // Assert
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var getResponse = await _client.GetAsync($"/api/posts/{post.Id}");
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
    }

    [Fact]
    public async Task DeletePost_NonExistent_Returns404()
    {
        await _client.AuthenticateAsync();

        // Act
        var response = await _client.DeleteAsync("/api/posts/999");

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}