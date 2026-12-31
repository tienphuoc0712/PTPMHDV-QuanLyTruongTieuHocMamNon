using BLL.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace SchoolManagement.Controllers;

[Route("api/files")]
public class FilesController(FileService files) : SchoolBase
{
    [HttpGet("students"), Authorize(Roles = "Admin,Teacher")]
    public async Task<IActionResult> Export(string format = "xlsx")
    {
        var csv = format == "csv";
        var data = await files.ExportAsync(IsAdmin, csv);
        return File(data, csv ? "text/csv"
            : "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            csv ? "hocsinh.csv" : "hocsinh.xlsx");
    }

    [HttpPost("students/import"), Authorize(Roles = "Admin"), RequestSizeLimit(2_000_000)]
    public async Task<IActionResult> Import(IFormFile file)
    {
        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (ext != ".csv" && ext != ".xlsx") return BadRequest();
        await using var stream = file.OpenReadStream();
        return Ok(await files.ImportAsync(stream, ext == ".csv"));
    }

    [HttpGet("report-card/{studentId}")]
    public async Task<IActionResult> ReportCard(int studentId, string schoolYear, string term) =>
        await files.ReportCardAsync(IsAdmin, studentId, schoolYear, term) is { } pdf
            ? File(pdf, "application/pdf", "phieudiem.pdf") : NotFound();
}