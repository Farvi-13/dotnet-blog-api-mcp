using System.ComponentModel.DataAnnotations;

namespace BlogApi.Auth;

// Перевіряється на старті (ValidateOnStart), тож застосунок не запуститься з порожнім або коротким ключем
public class JwtOptions
{
    [Required]
    public string Issuer { get; set; } = string.Empty;

    [Required]
    public string Audience { get; set; } = string.Empty;

    // HMAC-SHA256 потребує ключа щонайменше 256 біт (32 байти)
    [Required]
    [MinLength(32)]
    public string Key { get; set; } = string.Empty;

    [Range(1, 10080)]
    public int ExpirationMinutes { get; set; }
}
