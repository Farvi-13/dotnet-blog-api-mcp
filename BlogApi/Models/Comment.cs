using System.ComponentModel.DataAnnotations;

namespace BlogApi.Models;

public class Comment
{
    public int Id { get; set; }
    
    [MaxLength(100)]
    public string Author { get; set; } = string.Empty;
    
    [MaxLength(1000)]
    public string Text { get; set; } = string.Empty;
    
    public DateTime CreatedAt { get; set; }
    
    // Зовнішній ключ
    public int PostId { get; set; }

    // Навігаційна властивість
    public Post Post { get; set; } = null!;
}