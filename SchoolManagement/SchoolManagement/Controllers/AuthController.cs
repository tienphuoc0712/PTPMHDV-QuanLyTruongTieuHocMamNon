using System.Security.Claims;
using BLL.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace SchoolManagement.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(AuthService auth, IWebHostEnvironment env,
    ILogger<AuthController> logger) : ControllerBase
{
    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterDto dto)
    {
        var r = await auth.RegisterAsync(dto);
        return r.Succeeded ? Ok() : BadRequest(r.Errors);
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginDto dto)
    {
        var token = await auth.LoginAsync(dto);
        return token == null ? Unauthorized() : Ok(new { token });
    }

    [HttpPost("forgot-password")]
    public async Task<IActionResult> Forgot([FromBody] string email)
    {
        var token = await auth.CreateResetTokenAsync(email);
        if (token != null && env.IsDevelopment()) logger.LogInformation("Reset token: {Token}", token);
        return Ok();
    }

    [HttpPost("reset-password")]
    public async Task<IActionResult> Reset(ResetDto dto) =>
        await auth.ResetPasswordAsync(dto) ? Ok() : BadRequest();

    [Authorize]
    [HttpGet("me")]
    public IActionResult Me() => Ok(new
    {
        name = User.Identity!.Name,
        roles = User.FindAll(ClaimTypes.Role).Select(c => c.Value)
    });
}