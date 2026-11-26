using System.Net;
using System.Net.Http.Json;
using BlogApi.Dtos;

namespace BlogApi.Tests;

public class CommentsApiTests : IDisposable
{
    private readonly BlogApiFactory _factory;
    private readonly HttpClient _client;

    public CommentsApiTests()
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

    // Допоміжний метод: створює пост через API і повертає його
    private async Task<PostResponse> CreatePostAsync()
    {
        if (_client.DefaultRequestHeaders.Authorization is null)
            await _client.AuthenticateAsync();
        
        var request = new CreatePostRequest { Title = "Пост для коментарів", Content = "Текст" };
        var response = await _client.PostAsJsonAsync("/api/posts", request);
        response.EnsureSuccessStatusCode();

        var post = await response.Content.ReadFromJsonAsync<PostResponse>();
        return post!;
    }

    [Fact]
    public async Task CreateComment_PostDoesNotExist_Returns404()
    {
        // Arrange
        var request = new CreateCommentRequest { Author = "Віталій", Text = "Коментар" };

        // Act
        var response = await _client.PostAsJsonAsync("/api/posts/999/comments", request);

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task CreateComment_EmptyAuthor_Returns400()
    {
        // Arrange — пост існує, тож єдина причина помилки — валідація
        var post = await CreatePostAsync();
        var request = new { author = "", text = "Коментар" };

        // Act
        var response = await _client.PostAsJsonAsync($"/api/posts/{post.Id}/comments", request);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task GetPost_WithComments_ReturnsComments()
    {
        // Arrange
        var post = await CreatePostAsync();
        var commentsUrl = $"/api/posts/{post.Id}/comments";

        await _client.PostAsJsonAsync(commentsUrl,
            new CreateCommentRequest { Author = "Віталій", Text = "Перший коментар" });
        await _client.PostAsJsonAsync(commentsUrl,
            new CreateCommentRequest { Author = "Олена", Text = "Другий коментар" });

        // Act
        var response = await _client.GetAsync($"/api/posts/{post.Id}");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var details = await response.Content.ReadFromJsonAsync<PostDetailsResponse>();
        Assert.NotNull(details);
        Assert.Equal(2, details.Comments.Count);
        Assert.Contains(details.Comments, c => c.Author == "Віталій");
        Assert.Contains(details.Comments, c => c.Author == "Олена");
    }
}