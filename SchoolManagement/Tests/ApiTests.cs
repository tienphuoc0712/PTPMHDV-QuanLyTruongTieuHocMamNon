using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using BLL.Services;
using DAL;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Tests;

public class ApiFactory : WebApplicationFactory<Program>
{
    private const string Password = "Test@123456";
    private static readonly string Connection = Environment.GetEnvironmentVariable("TEST_DB")
        ?? @"Server=(localdb)\MSSQLLocalDB;Database=SchoolManagement_Test;Trusted_Connection=True;TrustServerCertificate=True";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        if (!Connection.Contains("_Test")) throw new InvalidOperationException("Chỉ dùng database test");
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(Connection).Options;
        using (var db = new AppDbContext(options, new FakeUser()))
        {
            db.Database.EnsureDeleted();
            db.Database.Migrate();
        }
        builder.UseSetting("ConnectionStrings:Default", Connection);
        builder.UseSetting("ConnectionStrings:Redis", "");
        builder.UseSetting("Jwt:Key", "khoa-chi-dung-cho-test-dai-hon-32-ky-tu");
        builder.UseSetting("Admin:Password", Password);
        builder.UseSetting("Seed:Demo", "false");
    }

    // Lấy token trực tiếp từ service để không bị giới hạn 5 lần đăng nhập/phút
    public async Task<HttpClient> ClientAsync(string? role = null)
    {
        var client = CreateClient(new WebApplicationFactoryClientOptions
        { BaseAddress = new Uri("https://localhost") });
        if (role == null) return client;

        using var scope = Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var email = role == "Admin" ? "admin@school.local" : $"{role.ToLower()}@test.local";
        if (await users.FindByEmailAsync(email) == null)
        {
            var user = new AppUser { UserName = email, Email = email, FullName = role };
            await users.CreateAsync(user, Password);
            await users.AddToRoleAsync(user, role);
        }
        var token = await scope.ServiceProvider.GetRequiredService<AuthService>()
            .LoginAsync(new LoginDto(email, Password));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }
}

public class ApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private record Created(int Id);

    [Fact]
    public async Task Health_IsOk()
    {
        var client = await factory.ClientAsync();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health")).StatusCode);
    }

    [Fact]
    public async Task Permissions_AreEnforced()
    {
        var guest = await factory.ClientAsync();
        var parent = await factory.ClientAsync("Parent");
        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.GetAsync("/api/students")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await parent.GetAsync("/api/admin/users")).StatusCode);
    }

    [Fact]
    public async Task RegisterAndLogin()
    {
        var client = await factory.ClientAsync();
        var account = new { fullName = "Mới", email = "moi@test.local", password = "Test@123456" };
        (await client.PostAsJsonAsync("/api/auth/register", account)).EnsureSuccessStatusCode();
        (await client.PostAsJsonAsync("/api/auth/login", account)).EnsureSuccessStatusCode();

        var wrong = await client.PostAsJsonAsync("/api/auth/login",
            new { email = "moi@test.local", password = "sai" });
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
    }

    [Fact]
    public async Task Admin_CanManageSchoolData()
    {
        var admin = await factory.ClientAsync("Admin");

        async Task<int> Post(string url, object body)
        {
            var response = await admin.PostAsJsonAsync(url, body);
            response.EnsureSuccessStatusCode();
            return (await response.Content.ReadFromJsonAsync<Created>())!.Id;
        }

        var classId = await Post("/api/classes", new { name = "Test 1" });
        var parentId = await Post("/api/parents", new { fullName = "PH", phone = "0911111111" });
        await Post("/api/students", new
        { fullName = "Bé Test", dateOfBirth = "2021-01-01", classRoomId = classId, parentId, version = 1 });
        (await admin.PostAsJsonAsync("/api/teachers", new { fullName = "Cô Test" })).EnsureSuccessStatusCode();

        Assert.Contains("Test 1", await admin.GetStringAsync("/api/classes"));
        Assert.Contains("total", await admin.GetStringAsync("/api/students?search=Test"));
        Assert.Contains("total", await admin.GetStringAsync("/api/teachers"));
        Assert.Contains("total", await admin.GetStringAsync("/api/parents/search"));
        (await admin.GetAsync("/api/statistics/dashboard")).EnsureSuccessStatusCode();
        (await admin.GetAsync("/api/admin/audit-logs")).EnsureSuccessStatusCode();
    }
}