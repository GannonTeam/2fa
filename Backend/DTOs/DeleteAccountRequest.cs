using System.ComponentModel.DataAnnotations;

namespace Backend.DTOs;

public class DeleteAccountRequest
{
    [Required]
    public string CurrentPassword { get; set; } = string.Empty;
}
