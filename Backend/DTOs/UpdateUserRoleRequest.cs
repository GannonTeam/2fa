using System.ComponentModel.DataAnnotations;

namespace Backend.DTOs;

public class UpdateUserRoleRequest
{
    [Required]
    public string Role { get; set; } = string.Empty;
}
