using System.ComponentModel.DataAnnotations;

namespace Agenda.Infrastructure.Security;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    [Required]
    public string Issuer { get; set; } = null!;

    [Required]
    public string Audience { get; set; } = null!;

    /// <summary>Chave HMAC-SHA256: no mínimo 32 caracteres.</summary>
    [Required, MinLength(32)]
    public string Secret { get; set; } = null!;

    [Range(1, 1440)]
    public int ExpirationMinutes { get; set; } = 60;
}
