using BLL.Services;
using Microsoft.AspNetCore.Mvc;

namespace SchoolManagement.Controllers;

[Route("api/messages")]
public class MessagesController(MessageService service) : SchoolBase
{
    [HttpGet("contacts")]
    public async Task<IActionResult> Contacts() => Ok(await service.ContactsAsync(IsAdmin));

    [HttpGet("{userId}")]
    public async Task<IActionResult> Thread(string userId) =>
        await service.ThreadAsync(IsAdmin, userId) is { } x ? Ok(x) : NotFound();

    [HttpPost]
    public async Task<IActionResult> Send(MessageDto dto) =>
        Reply(await service.SendAsync(IsAdmin, dto));
}