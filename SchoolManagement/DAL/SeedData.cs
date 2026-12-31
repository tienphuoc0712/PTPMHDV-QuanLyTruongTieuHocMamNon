using Microsoft.EntityFrameworkCore;

namespace DAL;

public static class SeedData
{
    public static async Task RunAsync(AppDbContext db)
    {
        if (await db.Classes.AnyAsync(c => c.Name == "Mẫu 01")) return;   // đã tạo rồi

        var random = new Random(1);
        string[] ho = ["Nguyễn", "Trần", "Lê", "Phạm", "Hoàng", "Vũ", "Đặng", "Bùi"];
        string[] dem = ["Văn", "Thị", "Minh", "Gia", "Ngọc", "Bảo"];
        string[] ten = ["An", "Bình", "Chi", "Dũng", "Hà", "Khang", "Linh", "Nam", "Phúc", "Vy"];
        string Name() => $"{ho[random.Next(ho.Length)]} {dem[random.Next(dem.Length)]} {ten[random.Next(ten.Length)]}";

        var classes = Enumerable.Range(1, 10).Select(i => new ClassRoom
        { Name = $"Mẫu {i:00}", Teacher = new Teacher { FullName = Name() } }).ToList();
        var parents = Enumerable.Range(1, 300).Select(i => new Parent
        { FullName = Name(), Phone = $"098{i:0000000}" }).ToList();
        var students = Enumerable.Range(0, 300).Select(i => new Student
        {
            FullName = Name(),
            DateOfBirth = new DateOnly(2017, 1, 1).AddDays(random.Next(1800)),
            ClassRoom = classes[i % 10],
            Parent = parents[i]
        }).ToList();

        var days = new List<DateOnly>();
        for (var d = DateOnly.FromDateTime(DateTime.Today); days.Count < 10; d = d.AddDays(-1))
            if (d.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday)) days.Add(d);

        var attendances = students.SelectMany(s => days.Select(d =>
        {
            var x = random.Next(100);
            return new Attendance
            {
                Student = s,
                Date = d,
                Status = x < 90 ? AttendanceStatus.Present
                       : x < 95 ? AttendanceStatus.Excused : AttendanceStatus.Absent
            };
        })).ToList();

        var reports = students.SelectMany(s => new[] { "Toán", "Tiếng Việt" }.Select(subject =>
            new Report
            {
                Student = s,
                SchoolYear = "2026-2027",
                Term = "HK1",
                Subject = subject,
                Score = random.Next(50, 101) / 10m
            })).ToList();

        db.AddRange(classes);
        db.AddRange(students);
        db.AddRange(attendances);
        db.AddRange(reports);
        await db.SaveChangesAsync();
    }
}