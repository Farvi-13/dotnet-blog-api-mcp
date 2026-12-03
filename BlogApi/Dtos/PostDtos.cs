using System.ComponentModel.DataAnnotations;
using BlogApi.Models;

namespace BlogApi.Dtos;

// Що клієнт надсилає при створенні
public record CreatePostRequest
{
    [Required]
    [StringLength(200, MinimumLength = 3)]
    public string Title { get; init; } = string.Empty;

    [Required]
    [StringLength(Post.ContentMaxLength)]
    public string Content { get; init; } = string.Empty;
}

// Що клієнт надсилає при оновленні
public record UpdatePostRequest
{
    [Required]
    [StringLength(200, MinimumLength = 3)]
    public string Title { get; init; } = string.Empty;

    [Required]
    [StringLength(Post.ContentMaxLength)]
    public string Content { get; init; } = string.Empty;
}

// Що API повертає клієнту
public record PostResponse(
    int Id,
    string Title,
    string Content,
    DateTime CreatedAt,
    DateTime? UpdatedAt,
    int AuthorId,
    string AuthorName);

// Короткий результат пошуку (без контенту)
public record PostSummaryResponse(int Id, string Title, DateTime CreatedAt);

public record PostDetailsResponse(
    int Id,
    string Title,
    string Content,
    DateTime CreatedAt,
    DateTime? UpdatedAt,
    int AuthorId,
    string AuthorName,
    List<CommentResponse> Comments);