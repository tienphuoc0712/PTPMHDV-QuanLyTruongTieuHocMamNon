using BLL.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace SchoolManagement.Controllers;

[Route("api/notifications")]
public class NotificationsController(NoticeService service) : SchoolBase
{
    [HttpGet]
    public async Task<IActionResult> Mine() => Ok(await service.MineAsync());

    [HttpPut("{id}/read")]
    public async Task<IActionResult> Read(int id) => Reply(await service.ReadAsync(id));

    [HttpPost("event"), Authorize(Roles = "Admin,Teacher")]
    public async Task<IActionResult> Send(EventDto dto)
    {
        var (r, count) = await service.SendEventAsync(IsAdmin, dto);
        return r == Result.Ok ? Ok(new { count }) : Reply(r);
    }
}