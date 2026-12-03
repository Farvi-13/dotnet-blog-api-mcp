using System.ComponentModel.DataAnnotations;

namespace BlogApi.Models;

public class User
{
    public int Id { get; set; }

    [MaxLength(256)]
    public string Email { get; set; } = string.Empty;

    // Ім'я, яке показується як автор постів (не унікальне)
    [MaxLength(50)]
    public string DisplayName { get; set; } = string.Empty;

    public string PasswordHash { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }
    
    public List<Post> Posts { get; set; } = new();
}