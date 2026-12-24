using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using DAL;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

namespace BLL.Services;

public record RegisterDto(string FullName, string Email, string Password);
public record LoginDto(string Email, string Password);
public record ResetDto(string Email, string Token, string NewPassword);

public class AuthService(UserManager<AppUser> users, IConfiguration config)
{
    public async Task<IdentityResult> RegisterAsync(RegisterDto dto)
    {
        var user = new AppUser { UserName = dto.Email, Email = dto.Email, FullName = dto.FullName };
        var result = await users.CreateAsync(user, dto.Password);
        if (result.Succeeded) await users.AddToRoleAsync(user, "Parent");
        return result;
    }

    public async Task<string?> LoginAsync(LoginDto dto)
    {
        var user = await users.FindByEmailAsync(dto.Email);
        if (user == null || await users.IsLockedOutAsync(user)) return null;
        if (!await users.CheckPasswordAsync(user, dto.Password))
        {
            await users.AccessFailedAsync(user);
            return null;
        }
        await users.ResetAccessFailedCountAsync(user);

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id),
            new(ClaimTypes.Name, user.FullName)
        };
        claims.AddRange((await users.GetRolesAsync(user)).Select(r => new Claim(ClaimTypes.Role, r)));

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(config["Jwt:Key"]!));
        var token = new JwtSecurityToken("SchoolApi", "SchoolClient", claims,
            expires: DateTime.UtcNow.AddHours(2),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public async Task<string?> CreateResetTokenAsync(string email)
    {
        var user = await users.FindByEmailAsync(email);
        return user == null ? null : await users.GeneratePasswordResetTokenAsync(user);
    }

    public async Task<bool> ResetPasswordAsync(ResetDto dto)
    {
        var user = await users.FindByEmailAsync(dto.Email);
        return user != null &&
            (await users.ResetPasswordAsync(user, dto.Token, dto.NewPassword)).Succeeded;
    }
}