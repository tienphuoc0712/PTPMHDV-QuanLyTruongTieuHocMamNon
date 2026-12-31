using System.Text;
using System.Threading.RateLimiting;
using BLL.Services;
using DAL;
using Hangfire;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using SchoolManagement.Middlewares;
using SchoolManagement.Services;
using Serilog;
using Serilog.Events;
using Serilog.Formatting.Compact;

var builder = WebApplication.CreateBuilder(args);
var connection = builder.Configuration.GetConnectionString("Default");
var redis = builder.Configuration.GetConnectionString("Redis");

// Log có cấu trúc (JSON), mỗi ngày một file
builder.Host.UseSerilog((_, log) => log
    .MinimumLevel.Information()
    .MinimumLevel.Override("Microsoft.AspNetCore", LogEventLevel.Warning)
    .MinimumLevel.Override("Microsoft.EntityFrameworkCore", LogEventLevel.Warning)
    .WriteTo.Console()
    .WriteTo.File(new CompactJsonFormatter(), "Logs/log-.json", rollingInterval: RollingInterval.Day));

// Có Redis thì dùng Redis, chưa có thì cache trong bộ nhớ
if (string.IsNullOrEmpty(redis)) builder.Services.AddDistributedMemoryCache();
else builder.Services.AddStackExchangeRedisCache(o => o.Configuration = redis);

builder.Services.AddDbContext<AppDbContext>(o => o.UseSqlServer(connection));
builder.Services.AddHangfire(c => c.UseSimpleAssemblyNameTypeSerializer()
    .UseRecommendedSerializerSettings()
    .UseSqlServerStorage(connection));
builder.Services.AddHangfireServer();

builder.Services.AddIdentityCore<AppUser>(o => o.User.RequireUniqueEmail = true)
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<AppDbContext>()
    .AddDefaultTokenProviders();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o => o.TokenValidationParameters = new TokenValidationParameters
    {
        ValidIssuer = "SchoolApi",
        ValidAudience = "SchoolClient",
        IssuerSigningKey = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(builder.Configuration["Jwt:Key"]!))
    });

// CORS: chỉ cho phép các địa chỉ khai báo trong cấu hình Cors:Origins
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p
    .WithOrigins(builder.Configuration.GetSection("Cors:Origins").Get<string[]>() ?? [])
    .AllowAnyHeader().AllowAnyMethod()));

// Giới hạn tần suất: đăng nhập 5 lần/phút, các request khác 300 lần/phút cho mỗi IP
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(ctx =>
    {
        var ip = ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        var auth = HttpMethods.IsPost(ctx.Request.Method)
                   && ctx.Request.Path.StartsWithSegments("/api/auth");
        return RateLimitPartition.GetFixedWindowLimiter(auth ? "auth:" + ip : ip,
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = auth ? 5 : 300,
                Window = TimeSpan.FromMinutes(1)
            });
    });
});

var health = builder.Services.AddHealthChecks().AddDbContextCheck<AppDbContext>("database");
if (!string.IsNullOrEmpty(redis))
    health.AddAsyncCheck("redis", async () =>
    {
        using var mux = await StackExchange.Redis.ConnectionMultiplexer.ConnectAsync(redis);
        await mux.GetDatabase().PingAsync();
        return Microsoft.Extensions.Diagnostics.HealthChecks.HealthCheckResult.Healthy();
    });

builder.Services.AddProblemDetails();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, CurrentUser>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<AdminService>();
builder.Services.AddScoped<SchoolService>();
builder.Services.AddScoped<ParentService>();
builder.Services.AddScoped<PeopleService>();
builder.Services.AddScoped<AttendanceService>();
builder.Services.AddScoped<MessageService>();
builder.Services.AddScoped<HealthService>();
builder.Services.AddScoped<ResultService>();
builder.Services.AddScoped<StatisticService>();
builder.Services.AddScoped<FileService>();
builder.Services.AddScoped<MessageSender>();
builder.Services.AddScoped<AlertService>();
builder.Services.AddScoped<NoticeService>();

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(o =>
{
    o.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT"
    });
    o.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        [new OpenApiSecurityScheme
        {
            Reference = new OpenApiReference
            { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
        }] = Array.Empty<string>()
    });
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
    foreach (var name in new[] { "Admin", "Teacher", "Parent" })
        if (!await roles.RoleExistsAsync(name))
            await roles.CreateAsync(new IdentityRole(name));

    var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
    const string email = "admin@school.local";
    if (await users.FindByEmailAsync(email) == null)
    {
        var admin = new AppUser { UserName = email, Email = email, FullName = "Quản trị viên" };
        var r = await users.CreateAsync(admin, app.Configuration["Admin:Password"]!);
        if (r.Succeeded) await users.AddToRoleAsync(admin, "Admin");
    }
}

if (app.Environment.IsDevelopment() && app.Configuration.GetValue<bool>("Seed:Demo"))
{
    using var seedScope = app.Services.CreateScope();
    await SeedData.RunAsync(seedScope.ServiceProvider.GetRequiredService<AppDbContext>());
}
app.UseExceptionHandler();
app.UseSerilogRequestLogging();
app.Use(async (ctx, next) =>
{
    ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
    ctx.Response.Headers["X-Frame-Options"] = "DENY";
    ctx.Response.Headers["Referrer-Policy"] = "no-referrer";
    await next();
});

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
    app.UseHangfireDashboard("/hangfire");
}
else app.UseHsts();

app.UseHttpsRedirection();
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseCors();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.UseMiddleware<CacheMiddleware>();
app.MapControllers();
app.MapHealthChecks("/health", new HealthCheckOptions
{
    ResponseWriter = (ctx, report) => ctx.Response.WriteAsJsonAsync(new
    {
        status = report.Status.ToString(),
        checks = report.Entries.ToDictionary(e => e.Key, e => e.Value.Status.ToString())
    })
}).DisableRateLimiting();
app.Run();

public partial class Program;   // dùng cho integration test ở mục 6.3