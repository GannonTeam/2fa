using System.ComponentModel.DataAnnotations;

namespace Backend.DTOs;

public class UpdateAccountRequest
{
    [Required]
    public string CurrentPassword { get; set; } = string.Empty;

    [EmailAddress]
    public string? NewEmail { get; set; }

    [MinLength(8)]
    public string? NewPassword { get; set; }
}
