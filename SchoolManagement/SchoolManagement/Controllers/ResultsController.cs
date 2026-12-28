using BLL.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace SchoolManagement.Controllers;

[Route("api/results")]
public class ResultsController(ResultService service) : SchoolBase
{
    [HttpGet]
    public async Task<IActionResult> List(int studentId, string? schoolYear, string? term) =>
        await service.ListAsync(IsAdmin, studentId, schoolYear, term) is { } x ? Ok(x) : NotFound();

    [HttpPost, Authorize(Roles = "Admin,Teacher")]
    public async Task<IActionResult> Save(ResultDto dto) =>
        Reply(await service.SaveAsync(IsAdmin, dto));

    [HttpDelete("{id}"), Authorize(Roles = "Admin,Teacher")]
    public async Task<IActionResult> Delete(int id) =>
        Reply(await service.DeleteAsync(IsAdmin, id));
}