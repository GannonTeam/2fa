using System.ComponentModel.DataAnnotations;

namespace Backend.DTOs;

public class PasskeyRegisterOptionsRequest
{
    [Required]
    public string Email { get; set; } = string.Empty;
}
