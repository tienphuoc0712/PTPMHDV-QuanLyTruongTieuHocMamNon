using BLL.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace SchoolManagement.Controllers;

[Route("api/health-notes")]
public class HealthController(HealthService service) : SchoolBase
{
    [HttpPut("{studentId}"), Authorize(Roles = "Admin,Teacher")]
    public async Task<IActionResult> Update(int studentId, HealthDto dto) =>
        Reply(await service.UpdateAsync(IsAdmin, studentId, dto));
}