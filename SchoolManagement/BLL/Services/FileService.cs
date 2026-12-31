using System.Globalization;
using System.Text;
using ClosedXML.Excel;
using DAL;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualBasic.FileIO;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace BLL.Services;

public record ImportResult(int Imported, List<string> Errors);

public class FileService(AppDbContext db, ICurrentUser current)
{
    static FileService() =>
    QuestPDF.Settings.License = LicenseType.Community;
    private static readonly string[] Header =
        ["Họ tên", "Ngày sinh", "Lớp", "SĐT phụ huynh", "Sức khỏe", "Chế độ ăn"];

    private IQueryable<Student> Visible(bool isAdmin) => db.Students.Where(s => isAdmin
        || s.ClassRoom!.Teacher!.UserId == current.Id || s.Parent!.UserId == current.Id);

    public async Task<byte[]> ExportAsync(bool isAdmin, bool csv)
    {
        var list = await Visible(isAdmin).AsNoTracking()
            .OrderBy(s => s.ClassRoom!.Name).ThenBy(s => s.FullName)
            .Select(s => new
            {
                s.FullName,
                s.DateOfBirth,
                Class = s.ClassRoom!.Name,
                s.Parent!.Phone,
                s.HealthNote,
                s.DietNote
            }).ToListAsync();
        var rows = list.Select(s => new[]
        {
            s.FullName, s.DateOfBirth.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture),
            s.Class, s.Phone, s.HealthNote ?? "", s.DietNote ?? ""
        }).Prepend(Header).ToList();

        if (csv)
        {
            // chặn ô bắt đầu bằng = + - @ để Excel không chạy như công thức
            static string Cell(string v) => "\"" +
                (v.Length > 0 && "=+-@".Contains(v[0]) ? "'" + v : v).Replace("\"", "\"\"") + "\"";
            var text = string.Join("\r\n", rows.Select(r => string.Join(",", r.Select(Cell))));
            return Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(text)).ToArray();
        }

        using var wb = new XLWorkbook();
        var ws = wb.AddWorksheet("Hoc sinh");
        ws.Columns(1, 6).Style.NumberFormat.Format = "@";
        for (var r = 0; r < rows.Count; r++)
            for (var c = 0; c < Header.Length; c++)
                ws.Cell(r + 1, c + 1).Value = rows[r][c];
        ws.Row(1).Style.Font.Bold = true;
        ws.Columns().AdjustToContents();
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    private static List<(int Line, string[] Cells)> Read(Stream stream, bool csv)
    {
        var result = new List<(int, string[])>();
        if (csv)
        {
            var text = new StreamReader(stream, Encoding.UTF8).ReadToEnd();
            using var parser = new TextFieldParser(new StringReader(text));
            parser.SetDelimiters(text.Split('\n')[0].Contains(';') ? ";" : ",");
            parser.HasFieldsEnclosedInQuotes = true;
            var line = 0;
            while (!parser.EndOfData)
            {
                var f = parser.ReadFields()!;
                if (++line > 1)
                    result.Add((line, Enumerable.Range(0, 6)
                        .Select(i => i < f.Length ? f[i].Trim() : "").ToArray()));
            }
            return result;
        }

        using var wb = new XLWorkbook(stream);
        foreach (var row in wb.Worksheet(1).RowsUsed().Where(r => r.RowNumber() > 1))
            result.Add((row.RowNumber(), Enumerable.Range(1, 6).Select(i =>
            {
                var cell = row.Cell(i);
                return cell.DataType == XLDataType.DateTime
                    ? cell.GetDateTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                    : cell.GetFormattedString().Trim();
            }).ToArray()));
        return result;
    }

    public async Task<ImportResult> ImportAsync(Stream stream, bool csv)
    {
        List<(int Line, string[] Cells)> rows;
        try { rows = Read(stream, csv); }
        catch (Exception) { return new(0, ["Không đọc được file"]); }
        if (rows.Count is 0 or > 1000) return new(0, ["File phải có từ 1 đến 1000 dòng dữ liệu"]);

        var classes = (await db.Classes.ToListAsync())
            .ToLookup(c => c.Name, StringComparer.OrdinalIgnoreCase);
        var parents = (await db.Parents.ToListAsync()).ToLookup(p => p.Phone);
        var existing = (await db.Students
                .Select(s => new { s.FullName, s.DateOfBirth, s.ClassRoomId }).ToListAsync())
            .Select(s => (s.FullName.ToLower(), s.DateOfBirth, s.ClassRoomId)).ToHashSet();

        var errors = new List<string>();
        var students = new List<Student>();
        foreach (var (line, c) in rows)
        {
            var phone = c[3].Length == 9 ? "0" + c[3] : c[3];
            var room = classes[c[2]].FirstOrDefault();
            var matches = parents[phone].ToList();
            var okDate = DateOnly.TryParseExact(c[1], new[] { "yyyy-MM-dd", "d/M/yyyy" },
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var dob);

            string? error = null;
            if (c[0].Length is 0 or > 100) error = "họ tên trống hoặc quá dài";
            else if (!okDate || dob >= DateOnly.FromDateTime(DateTime.Today)) error = "ngày sinh sai";
            else if (room == null) error = $"không có lớp '{c[2]}'";
            else if (matches.Count != 1) error = $"SĐT '{phone}' không khớp đúng một phụ huynh";
            else if (c[4].Length > 1000 || c[5].Length > 1000) error = "ghi chú quá dài";
            else if (!existing.Add((c[0].ToLower(), dob, room.Id))) error = "học sinh đã tồn tại";

            if (error != null) errors.Add($"Dòng {line}: {error}");
            else students.Add(new Student
            {
                FullName = c[0],
                DateOfBirth = dob,
                ClassRoomId = room!.Id,
                ParentId = matches[0].Id,
                HealthNote = c[4],
                DietNote = c[5]
            });
        }
        if (errors.Count > 0) return new(0, errors.Take(20).ToList());

        db.Students.AddRange(students);
        await db.SaveChangesAsync();
        return new(students.Count, []);
    }

    public async Task<byte[]?> ReportCardAsync(bool isAdmin, int studentId, string year, string term)
    {
        var s = await Visible(isAdmin).Where(x => x.Id == studentId)
            .Select(x => new { x.FullName, x.DateOfBirth, Class = x.ClassRoom!.Name })
            .FirstOrDefaultAsync();
        if (s == null) return null;
        var items = await db.Reports
            .Where(r => r.StudentId == studentId && r.SchoolYear == year && r.Term == term)
            .OrderBy(r => r.Subject).ToListAsync();
        var scores = items.Where(x => x.Score != null).Select(x => x.Score!.Value).ToList();

        static IContainer Box(IContainer c) => c.Border(0.5f).Padding(5);

        return Document.Create(doc => doc.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(40);
            page.DefaultTextStyle(t => t.FontSize(11));
            page.Header().Column(col =>
            {
                col.Item().AlignCenter().Text("PHIẾU ĐIỂM").FontSize(18).Bold();
                col.Item().AlignCenter().Text($"Năm học {year} - {term}");
                col.Item().PaddingTop(15).Text($"Học sinh: {s.FullName}");
                col.Item().Text($"Ngày sinh: {s.DateOfBirth:dd/MM/yyyy}    Lớp: {s.Class}");
            });
            page.Content().PaddingVertical(15).Column(col =>
            {
                col.Item().Table(table =>
                {
                    table.ColumnsDefinition(d =>
                    {
                        d.RelativeColumn(3);
                        d.RelativeColumn(1);
                        d.RelativeColumn(4);
                    });
                    table.Header(h =>
                    {
                        h.Cell().Element(Box).Text("Môn / lĩnh vực").Bold();
                        h.Cell().Element(Box).Text("Điểm").Bold();
                        h.Cell().Element(Box).Text("Nhận xét").Bold();
                    });
                    foreach (var r in items)
                    {
                        table.Cell().Element(Box).Text(r.Subject);
                        table.Cell().Element(Box).Text(r.Score?.ToString("0.##") ?? "");
                        table.Cell().Element(Box).Text(r.Comment ?? "");
                    }
                });
                if (scores.Count > 0)
                    col.Item().PaddingTop(10).Text($"Điểm trung bình: {scores.Average():0.00}").Bold();
            });
            page.Footer().AlignRight().Text($"Ngày in: {DateTime.Now:dd/MM/yyyy}");
        })).GeneratePdf();
    }
}