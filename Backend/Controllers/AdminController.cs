using Backend.Data;
using Backend.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Backend.Controllers;

[ApiController]
[Route("admin")]
[Authorize(Roles = "admin")]
public class AdminController : ControllerBase
{
    private readonly AppDbContext _db;

    public AdminController(AppDbContext db)
    {
        _db = db;
    }

    // GET /admin/users
    [HttpGet("users")]
    public async Task<IActionResult> GetUsers()
    {
        var users = await _db.Users
            .OrderBy(u => u.Id)
            .Select(u => new AdminUserDto
            {
                Id        = u.Id,
                Email     = u.Email,
                Role      = u.Role,
                CreatedAt = u.CreatedAt
            })
            .ToListAsync();

        return Ok(users);
    }

    // POST /admin/users/{id}/role
    [HttpPost("users/{id}/role")]
    public async Task<IActionResult> UpdateUserRole(int id, [FromBody] UpdateUserRoleRequest request)
    {
        var allowed = new HashSet<string> { "admin", "regular" };
        if (!allowed.Contains(request.Role))
            return BadRequest(new { error = "Role must be 'admin' or 'regular'." });

        var user = await _db.Users.FindAsync(id);
        if (user is null)
            return NotFound(new { error = "User not found." });

        user.Role = request.Role;
        await _db.SaveChangesAsync();

        return Ok(new { message = "Role updated." });
    }
}
