using BLL.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace SchoolManagement.Controllers;

[Route("api")]
[Authorize(Roles = "Admin")]
public class PeopleController(PeopleService people) : SchoolBase
{
    [HttpGet("teachers")]
    public async Task<IActionResult> Teachers(string? search, int page = 1, int size = 10) =>
        Ok(await people.TeachersAsync(search, page, size));

    [HttpPost("teachers")]
    public async Task<IActionResult> AddTeacher(PersonDto dto) =>
        Reply(await people.SaveTeacherAsync(null, dto));

    [HttpPut("teachers/{id}")]
    public async Task<IActionResult> EditTeacher(int id, PersonDto dto) =>
        Reply(await people.SaveTeacherAsync(id, dto));

    [HttpDelete("teachers/{id}")]
    public async Task<IActionResult> DeleteTeacher(int id) =>
        Reply(await people.DeleteTeacherAsync(id));

    [HttpGet("parents/search")]
    public async Task<IActionResult> Parents(string? search, int page = 1, int size = 10) =>
        Ok(await people.ParentsAsync(search, page, size));

    [HttpPut("parents/{id}")]
    public async Task<IActionResult> EditParent(int id, PersonDto dto) =>
        Reply(await people.UpdateParentAsync(id, dto));

    [HttpDelete("parents/{id}")]
    public async Task<IActionResult> DeleteParent(int id) =>
        Reply(await people.DeleteParentAsync(id));

    [HttpGet("accounts")]
    public async Task<IActionResult> Accounts(string role) => Ok(await people.AccountsAsync(role));
}