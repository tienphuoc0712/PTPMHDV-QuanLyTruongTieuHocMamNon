using BLL.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace SchoolManagement.Controllers;

[Route("api/statistics")]
[Authorize(Roles = "Admin,Teacher")]
public class StatisticsController(StatisticService service) : SchoolBase
{
    [HttpGet("dashboard")]
    public async Task<IActionResult> Dashboard() => Ok(await service.DashboardAsync(IsAdmin));

    [HttpGet("attendance")]
    public async Task<IActionResult> Attendance(int classId, DateOnly from, DateOnly to)
    {
        if (to < from || to.DayNumber - from.DayNumber > 366) return BadRequest();
        return await service.AttendanceAsync(IsAdmin, classId, from, to) is { } x ? Ok(x) : NotFound();
    }

    [HttpGet("results")]
    public async Task<IActionResult> Results(int classId, string schoolYear, string term) =>
        await service.ResultsAsync(IsAdmin, classId, schoolYear, term) is { } x ? Ok(x) : NotFound();
}