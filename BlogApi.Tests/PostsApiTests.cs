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
}