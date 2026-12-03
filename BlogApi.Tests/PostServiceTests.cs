using BlogApi.Data;
using BlogApi.Dtos;
using BlogApi.Models;
using BlogApi.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace BlogApi.Tests;

public class PostServiceTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly BlogDbContext _db;
    private readonly PostService _service;
    private readonly User _author;

    // Виконується перед КОЖНИМ тестом
    public PostServiceTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<BlogDbContext>()
            .UseSqlite(_connection)
            .Options;

        _db = new BlogDbContext(options);
        _db.Database.EnsureCreated();

        // Один автор на всі пости тесту (пост потребує FK на користувача)
        _author = new User
        {
            Email = $"{Guid.NewGuid()}@test.com",
            DisplayName = "Автор",
            PasswordHash = "hash",
            CreatedAt = DateTime.UtcNow
        };
        _db.Users.Add(_author);
        _db.SaveChanges();

        _service = new PostService(_db);
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    private async Task<Post> CreatePostAsync(string title, string content, DateTime? createdAt = null)
    {
        var post = new Post
        {
            Title = title,
            Content = content,
            CreatedAt = createdAt ?? DateTime.UtcNow,
            AuthorId = _author.Id
        };
        _db.Posts.Add(post);
        await _db.SaveChangesAsync();
        return post;
    }

    [Fact]
    public async Task SearchAsync_MatchInTitle_ReturnsPost()
    {
        // Arrange
        var post = await CreatePostAsync("Про ASP.NET Core", "Текст");
        await CreatePostAsync("Інша тема", "Текст");

        // Act
        var result = (await _service.SearchAsync("ASP.NET", 10)).ToList();

        // Assert
        var found = Assert.Single(result);
        Assert.Equal(post.Id, found.Id);
        Assert.Equal("Про ASP.NET Core", found.Title);
    }

    [Fact]
    public async Task SearchAsync_MatchInContent_ReturnsPost()
    {
        // Arrange
        var post = await CreatePostAsync("Заголовок", "Тут згадується EF Core");
        await CreatePostAsync("Інший заголовок", "Нічого цікавого");

        // Act
        var result = (await _service.SearchAsync("EF Core", 10)).ToList();

        // Assert
        var found = Assert.Single(result);
        Assert.Equal(post.Id, found.Id);
    }

    [Fact]
    public async Task SearchAsync_NoMatch_ReturnsEmpty()
    {
        // Arrange
        await CreatePostAsync("Заголовок", "Текст");

        // Act
        var result = await _service.SearchAsync("немає такого", 10);

        // Assert
        Assert.Empty(result);
    }

    [Fact]
    public async Task SearchAsync_MoreThanLimit_ReturnsNewestFirstUpToLimit()
    {
        // Arrange
        var now = DateTime.UtcNow;
        await CreatePostAsync("Пост 1", "спільне", now.AddHours(-3));
        var second = await CreatePostAsync("Пост 2", "спільне", now.AddHours(-2));
        var third = await CreatePostAsync("Пост 3", "спільне", now.AddHours(-1));

        // Act
        var result = (await _service.SearchAsync("спільне", 2)).ToList();

        // Assert
        Assert.Equal(2, result.Count);
        Assert.Equal(third.Id, result[0].Id);
        Assert.Equal(second.Id, result[1].Id);
    }

    [Fact]
    public async Task GetByIdAsync_PostReadFromDb_CreatedAtIsUtc()
    {
        // Arrange
        var post = await CreatePostAsync("Пост", "Текст");
        _db.ChangeTracker.Clear();   // інакше EF поверне вже відстежуваний об'єкт, а не прочитаний з бази

        // Act
        var result = await _service.GetByIdAsync(post.Id);

        // Assert
        Assert.NotNull(result);
        Assert.Equal(DateTimeKind.Utc, result.CreatedAt.Kind);
    }

    [Fact]
    public async Task SearchAsync_ProjectionFromDb_CreatedAtIsUtc()
    {
        // Arrange
        await CreatePostAsync("Пост для пошуку", "Текст");
        _db.ChangeTracker.Clear();

        // Act — проєкція одразу в DTO, без матеріалізації сутності
        var result = (await _service.SearchAsync("пошуку", 10)).ToList();

        // Assert
        var found = Assert.Single(result);
        Assert.Equal(DateTimeKind.Utc, found.CreatedAt.Kind);
    }

    [Fact]
    public async Task GetByIdAsync_ReturnsAuthorNameAndNullUpdatedAt()
    {
        // Arrange
        var post = await CreatePostAsync("Пост", "Текст");
        _db.ChangeTracker.Clear();

        // Act
        var result = await _service.GetByIdAsync(post.Id);

        // Assert
        Assert.NotNull(result);
        Assert.Equal("Автор", result.AuthorName);
        Assert.Null(result.UpdatedAt);
    }

    [Fact]
    public async Task UpdateAsync_ByAuthor_SetsUpdatedAtUtc()
    {
        // Arrange
        var post = await CreatePostAsync("Пост", "Текст");
        var request = new UpdatePostRequest { Title = "Новий заголовок", Content = "Новий текст" };

        // Act
        var result = await _service.UpdateAsync(post.Id, request, _author.Id);
        _db.ChangeTracker.Clear();   // читаємо з бази, щоб перевірити конвертер для DateTime?
        var updated = await _service.GetByIdAsync(post.Id);

        // Assert
        Assert.Equal(OperationResult.Success, result);
        Assert.NotNull(updated);
        Assert.NotNull(updated.UpdatedAt);
        Assert.Equal(DateTimeKind.Utc, updated.UpdatedAt.Value.Kind);
        Assert.Equal("Новий заголовок", updated.Title);
    }

    [Fact]
    public async Task UpdateAsync_ByOtherUser_ReturnsForbiddenAndDoesNotChange()
    {
        // Arrange
        var post = await CreatePostAsync("Пост", "Текст");
        var request = new UpdatePostRequest { Title = "Чужа правка", Content = "Текст" };

        // Act
        var result = await _service.UpdateAsync(post.Id, request, _author.Id + 1);
        _db.ChangeTracker.Clear();
        var unchanged = await _service.GetByIdAsync(post.Id);

        // Assert
        Assert.Equal(OperationResult.Forbidden, result);
        Assert.NotNull(unchanged);
        Assert.Equal("Пост", unchanged.Title);
        Assert.Null(unchanged.UpdatedAt);
    }
}
