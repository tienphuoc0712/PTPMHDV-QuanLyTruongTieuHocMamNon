using BLL.Services;
using Hangfire;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace SchoolManagement.Controllers;

[Route("api")]
public class AttendanceController(AttendanceService service, IBackgroundJobClient jobs) : SchoolBase
{
    [HttpGet("attendance"), Authorize(Roles = "Admin,Teacher")]
    public async Task<IActionResult> Sheet(int classId, DateOnly date) =>
        await service.SheetAsync(IsAdmin, classId, date) is { } x ? Ok(x) : NotFound();

    [HttpPost("attendance"), Authorize(Roles = "Admin,Teacher")]
    public async Task<IActionResult> Save(AttendanceDto dto)
    {
        var result = await service.SaveAsync(IsAdmin, dto);
        if (result == Result.Ok)
        {
            var (classId, date) = (dto.ClassId, dto.Date.ToString("yyyy-MM-dd"));
            jobs.Enqueue<AlertService>(a => a.SendAbsenceAsync(classId, date));
        }
        return Reply(result);
    }

    [HttpGet("attendance/student/{id}")]
    public async Task<IActionResult> History(int id) =>
        await service.HistoryAsync(IsAdmin, id) is { } x ? Ok(x) : NotFound();

    [HttpGet("leaves")]
    public async Task<IActionResult> Leaves() => Ok(await service.LeavesAsync(IsAdmin));

    [HttpPost("leaves"), Authorize(Roles = "Admin,Parent")]
    public async Task<IActionResult> Create(LeaveDto dto) =>
        Reply(await service.CreateLeaveAsync(IsAdmin, dto));

    [HttpPut("leaves/{id}/approve"), Authorize(Roles = "Admin,Teacher")]
    public async Task<IActionResult> Approve(int id) =>
        Reply(await service.DecideAsync(IsAdmin, id, null));

    [HttpPut("leaves/{id}/reject"), Authorize(Roles = "Admin,Teacher")]
    public async Task<IActionResult> Reject(int id, RejectDto dto) =>
        Reply(await service.DecideAsync(IsAdmin, id, dto.Reason));
}