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

    [Fact]
    public async Task GetPost_CommentsOrderedByCreation()
    {
        // Arrange
        var post = await CreatePostAsync();
        var commentsUrl = $"/api/posts/{post.Id}/comments";
        foreach (var text in new[] { "Перший", "Другий", "Третій" })
        {
            var r = await _client.PostAsJsonAsync(commentsUrl, new CreateCommentRequest { Author = "Гість", Text = text });
            r.EnsureSuccessStatusCode();
        }

        // Act
        var details = await _client.GetFromJsonAsync<PostDetailsResponse>($"/api/posts/{post.Id}");
        var list = await _client.GetFromJsonAsync<List<CommentResponse>>(commentsUrl);

        // Assert — і в деталях поста, і в окремому списку порядок однаковий
        Assert.Equal(new[] { "Перший", "Другий", "Третій" }, details!.Comments.Select(c => c.Text));
        Assert.Equal(new[] { "Перший", "Другий", "Третій" }, list!.Select(c => c.Text));
    }

    [Fact]
    public async Task DeleteComment_Exists_Returns204AndRemovesIt()
    {
        // Arrange
        var post = await CreatePostAsync();
        var createResponse = await _client.PostAsJsonAsync($"/api/posts/{post.Id}/comments",
            new CreateCommentRequest { Author = "Гість", Text = "Видали мене" });
        var comment = await createResponse.Content.ReadFromJsonAsync<CommentResponse>();

        // Act
        var response = await _client.DeleteAsync($"/api/posts/{post.Id}/comments/{comment!.Id}");

        // Assert
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var remaining = await _client.GetFromJsonAsync<List<CommentResponse>>($"/api/posts/{post.Id}/comments");
        Assert.Empty(remaining!);
    }

    [Fact]
    public async Task DeleteComment_WrongPostId_Returns404()
    {
        // Arrange — коментар належить першому посту, а видаляємо через другий
        var post = await CreatePostAsync();
        var otherPost = await CreatePostAsync();
        var createResponse = await _client.PostAsJsonAsync($"/api/posts/{post.Id}/comments",
            new CreateCommentRequest { Author = "Гість", Text = "Коментар" });
        var comment = await createResponse.Content.ReadFromJsonAsync<CommentResponse>();

        // Act
        var response = await _client.DeleteAsync($"/api/posts/{otherPost.Id}/comments/{comment!.Id}");

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}