using System.ComponentModel.DataAnnotations;

namespace BlogApi.Dtos;

public record CreateCommentRequest
{
    [Required]
    [StringLength(100, MinimumLength = 2)]
    public string Author { get; init; } = string.Empty;
    
    [Required]
    [StringLength(1000)]
    public string Text { get; init; } = string.Empty;
}

public record CommentResponse(int Id, string Author, string Text, DateTime CreatedAt);