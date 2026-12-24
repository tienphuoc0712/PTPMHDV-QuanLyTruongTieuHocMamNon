using BLL.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace SchoolManagement.Controllers;

[ApiController]
[Route("api/admin")]
[Authorize(Roles = "Admin")]
public class AdminController(AdminService admin) : ControllerBase
{
    [HttpGet("users")]
    public async Task<IActionResult> Users(string? search, int page = 1, int size = 20) =>
        Ok(await admin.GetUsersAsync(search, page, size));

    [HttpPut("users/{id}/role")]
    public async Task<IActionResult> SetRole(string id, [FromBody] string role) =>
        await admin.SetRoleAsync(id, role) ? Ok() : BadRequest();

    [HttpGet("audit-logs")]
    public async Task<IActionResult> Logs(int page = 1) => Ok(await admin.GetLogsAsync(page));
}