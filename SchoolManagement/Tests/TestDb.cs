using DAL;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Tests;

public class FakeUser : ICurrentUser
{
    public string? Id { get; set; }
}

// Lớp A (giáo viên "teacher") có bé An; lớp B có bé Bình
public sealed class TestDb : IDisposable
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    public FakeUser User { get; } = new();
    public AppDbContext Db { get; }
    public Student An { get; }
    public Student Binh { get; }

    public TestDb()
    {
        _connection.Open();
        Db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection).Options, User);
        Db.Database.EnsureCreated();

        foreach (var id in new[] { "teacher", "parent", "other" })
            Db.Users.Add(new AppUser { Id = id, UserName = id, Email = id + "@test.local", FullName = id });

        An = new Student
        {
            FullName = "An",
            DateOfBirth = new DateOnly(2021, 1, 1),
            ClassRoom = new ClassRoom
            { Name = "Lớp A", Teacher = new Teacher { FullName = "GV", UserId = "teacher" } },
            Parent = new Parent { FullName = "PH An", Phone = "0900000001", UserId = "parent" }
        };
        Binh = new Student
        {
            FullName = "Bình",
            DateOfBirth = new DateOnly(2020, 1, 1),
            ClassRoom = new ClassRoom { Name = "Lớp B" },
            Parent = new Parent { FullName = "PH Bình", Phone = "0900000002" }
        };
        Db.AddRange(An, Binh);
        Db.SaveChanges();
    }

    public static T Get<T>(object source, string name) =>
        (T)source.GetType().GetProperty(name)!.GetValue(source)!;

    public void Dispose()
    {
        Db.Dispose();
        _connection.Dispose();
    }
}