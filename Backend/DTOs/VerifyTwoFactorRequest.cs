using System.ComponentModel.DataAnnotations;

namespace Backend.DTOs;

public class VerifyTwoFactorRequest
{
    [Required]
    [EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Required]
    [StringLength(6, MinimumLength = 6)]
    public string Code { get; set; } = string.Empty;

    public bool RememberMe { get; set; }
}
