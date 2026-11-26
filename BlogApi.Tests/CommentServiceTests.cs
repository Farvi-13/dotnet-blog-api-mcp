using BlogApi.Data;
using BlogApi.Dtos;
using BlogApi.Models;
using BlogApi.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace BlogApi.Tests;

public class CommentServiceTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly BlogDbContext _db;
    private readonly CommentService _service;
    
    // Виконується перед КОЖНИМ тестом
    public CommentServiceTests()
    {
        // База в пам'яті існує, поки відкрите з'єднання
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<BlogDbContext>()
            .UseSqlite(_connection)
            .Options;

        _db = new BlogDbContext(options);
        _db.Database.EnsureCreated();   // створює таблиці за моделлю

        _service = new CommentService(_db);
    }
    
    // Виконується після КОЖНОГО тесту
    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }
    
    // Допоміжний метод, щоб не дублювати код
    private async Task<Post> CreatePostAsync()
    {
        var post = new Post
        {
            Title = "Тестовий пост", 
            Content = "Текст", 
            CreatedAt = DateTime.UtcNow,
            Author = new User
            {
                Email = $"{Guid.NewGuid()}@test.com",
                PasswordHash = "hash",
                CreatedAt = DateTime.UtcNow
            }
        };
        _db.Posts.Add(post);
        await _db.SaveChangesAsync();
        return post;
    }
    
    [Fact]
    public async Task CreateAsync_PostExists_ReturnsCreatedComment()
    {
        // Arrange
        var post = await CreatePostAsync();
        var request = new CreateCommentRequest { Author = "Віталій", Text = "Чудовий пост" };

        // Act
        var result = await _service.CreateAsync(post.Id, request);

        // Assert
        Assert.NotNull(result);
        Assert.True(result.Id > 0);
        Assert.Equal("Віталій", result.Author);
        Assert.Equal("Чудовий пост", result.Text);
    }
    
    private async Task<Comment> CreateCommentAsync(int postId)
    {
        var comment = new Comment
        {
            PostId = postId,
            Author = "Віталій",
            Text = "Тестовий коментар",
            CreatedAt = DateTime.UtcNow
        };
        _db.Comments.Add(comment);
        await _db.SaveChangesAsync();
        return comment;
    }

    [Fact]
    public async Task CreateAsync_PostDoesNotExist_ReturnsNull()
    {
        // Arrange
        var request = new CreateCommentRequest { Author = "Віталій", Text = "Коментар" };

        // Act
        var result = await _service.CreateAsync(999, request);

        // Assert
        Assert.Null(result);
    }
    
    [Fact]
    public async Task DeleteAsync_CommentExists_ReturnsTrueAndDeletes()
    {
        // Arrange
        var post = await CreatePostAsync();
        var comment = await CreateCommentAsync(post.Id);

        // Act
        var result = await _service.DeleteAsync(post.Id, comment.Id);

        // Assert
        Assert.True(result);
        var exists = await _db.Comments.AnyAsync(c => c.Id == comment.Id);
        Assert.False(exists);
    }
    
    [Fact]
    public async Task DeleteAsync_WrongPostId_ReturnsFalse()
    {
        // Arrange
        var post = await CreatePostAsync();
        var otherPost = await CreatePostAsync();
        var comment = await CreateCommentAsync(post.Id);

        // Act — коментар належить post, а видаляємо через otherPost
        var result = await _service.DeleteAsync(otherPost.Id, comment.Id);

        // Assert
        Assert.False(result);
        var exists = await _db.Comments.AnyAsync(c => c.Id == comment.Id);
        Assert.True(exists);
    }
    
    [Fact]
    public async Task GetByPostIdAsync_PostDoesNotExist_ReturnsNull()
    {
        // Act
        var result = await _service.GetByPostIdAsync(999);

        // Assert
        Assert.Null(result);
    }
    
    [Fact]
    public async Task GetByPostIdAsync_PostWithoutComments_ReturnsEmptyList()
    {
        // Arrange
        var post = await CreatePostAsync();

        // Act
        var result = await _service.GetByPostIdAsync(post.Id);

        // Assert
        Assert.NotNull(result);
        Assert.Empty(result);
    }

    [Fact]
    public async Task GetByPostIdAsync_PostWithComments_ReturnsOnlyThisPostComments()
    {
        // Arrange
        var post = await CreatePostAsync();
        var otherPost = await CreatePostAsync();
        await CreateCommentAsync(post.Id);
        await CreateCommentAsync(post.Id);
        await CreateCommentAsync(otherPost.Id);
        
        // Act
        var result = await _service.GetByPostIdAsync(post.Id);
        
        // Assert
        Assert.NotNull(result);
        Assert.Equal(2, result.Count());
    }
}