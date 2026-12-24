using BLL.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace SchoolManagement.Controllers;

[ApiController]
[Authorize]
public abstract class SchoolBase : ControllerBase
{
    protected bool IsAdmin => User.IsInRole("Admin");
    protected IActionResult Reply(Result r) => r switch
    {
        Result.Ok => Ok(),
        Result.NotFound => NotFound(),
        Result.Conflict => Conflict(),
        _ => BadRequest()
    };
}

[Route("api/students")]
public class StudentsController(SchoolService school) : SchoolBase
{
    [HttpGet]
    public async Task<IActionResult> List(string? search, int? classId, string? sort,
        bool desc = false, int page = 1, int size = 20) =>
        Ok(await school.GetStudentsAsync(IsAdmin, search, classId, sort, desc, page, size));

    [HttpGet("{id}")]
    public async Task<IActionResult> Get(int id) =>
        await school.GetStudentAsync(IsAdmin, id) is { } s ? Ok(s) : NotFound();

    [HttpPost, Authorize(Roles = "Admin")]
    public async Task<IActionResult> Create(StudentDto dto)
    {
        var (r, id) = await school.CreateStudentAsync(dto);
        return r == Result.Ok ? Ok(new { id }) : Reply(r);
    }

    [HttpPut("{id}"), Authorize(Roles = "Admin")]
    public async Task<IActionResult> Update(int id, StudentDto dto) =>
        Reply(await school.UpdateStudentAsync(id, dto));

    [HttpDelete("{id}"), Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(int id) => Reply(await school.DeleteStudentAsync(id));
}

[Route("api/classes")]
public class ClassesController(SchoolService school) : SchoolBase
{
    [HttpGet, Authorize(Roles = "Admin,Teacher")]
    public async Task<IActionResult> List(string? search, int page = 1, int size = 20) =>
        Ok(await school.GetClassesAsync(IsAdmin, search, page, size));

    [HttpPost, Authorize(Roles = "Admin")]
    public async Task<IActionResult> Create(ClassDto dto)
    {
        var (r, id) = await school.SaveClassAsync(null, dto);
        return r == Result.Ok ? Ok(new { id }) : Reply(r);
    }

    [HttpPut("{id}"), Authorize(Roles = "Admin")]
    public async Task<IActionResult> Update(int id, ClassDto dto) =>
        Reply((await school.SaveClassAsync(id, dto)).Item1);

    [HttpDelete("{id}"), Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(int id) => Reply(await school.DeleteClassAsync(id));
}

[Route("api/parents")]
public class ParentsController(SchoolService school) : SchoolBase
{
    [HttpPost, Authorize(Roles = "Admin")]
    public async Task<IActionResult> Create(ParentDto dto) =>
        Ok(new { id = await school.CreateParentAsync(dto) });
}