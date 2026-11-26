using System.ComponentModel.DataAnnotations;

namespace BlogApi.Models;

public class Post
{
    public int Id { get; set; }
    
    [MaxLength(200)]
    public string Title { get; set; } = string.Empty;
    
    public string Content { get; set; } = string.Empty;
    
    public DateTime CreatedAt { get; set; }
    
    public List<Comment> Comments { get; set; } = new();
    
    public int AuthorId { get; set; }
    public User Author { get; set; } = null!;
}