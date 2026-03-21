using System.ComponentModel.DataAnnotations;

namespace Backend.DTOs;

public class PasskeyAssertOptionsRequest
{
    [Required]
    public string Email { get; set; } = string.Empty;
}
