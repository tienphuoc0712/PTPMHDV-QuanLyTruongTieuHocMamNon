using BLL.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace SchoolManagement.Controllers;

[ApiController]
[Route("api/parents")]
[Authorize(Roles = "Admin")]
public class ParentListController(ParentService parents) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List() => Ok(await parents.GetAllAsync());
}