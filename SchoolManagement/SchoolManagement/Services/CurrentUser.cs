using System.Security.Claims;
using DAL;

namespace SchoolManagement.Services;

public class CurrentUser(IHttpContextAccessor http) : ICurrentUser
{
    public string? Id => http.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier);
}