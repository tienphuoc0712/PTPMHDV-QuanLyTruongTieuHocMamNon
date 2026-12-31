using System.Security.Claims;
using Microsoft.Extensions.Caching.Distributed;

namespace SchoolManagement.Middlewares;

public class CacheMiddleware(RequestDelegate next, IDistributedCache cache)
{
    private static readonly string[] Paths =
        ["/api/classes", "/api/teachers", "/api/parents", "/api/statistics"];

    public async Task InvokeAsync(HttpContext ctx)
    {
        if (!HttpMethods.IsGet(ctx.Request.Method))
        {
            await next(ctx);
            if (ctx.Response.StatusCode < 300)
                await cache.SetStringAsync("version", Guid.NewGuid().ToString());
            return;
        }

        var userId = ctx.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userId == null || !Paths.Any(p => ctx.Request.Path.StartsWithSegments(p)))
        {
            await next(ctx);
            return;
        }

        var version = await cache.GetStringAsync("version");
        var roles = string.Join(",", ctx.User.FindAll(ClaimTypes.Role).Select(c => c.Value));
        var key = $"{version}|{userId}|{roles}|{ctx.Request.Path}{ctx.Request.QueryString}";

        var saved = await cache.GetAsync(key);
        if (saved != null)
        {
            ctx.Response.ContentType = "application/json; charset=utf-8";
            ctx.Response.Headers["X-Cache"] = "HIT";
            await ctx.Response.Body.WriteAsync(saved);
            return;
        }

        var original = ctx.Response.Body;
        using var buffer = new MemoryStream();
        ctx.Response.Body = buffer;
        try
        {
            await next(ctx);
            if (ctx.Response.StatusCode == 200)
                await cache.SetAsync(key, buffer.ToArray(), new DistributedCacheEntryOptions
                { AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(60) });
            buffer.Position = 0;
            await buffer.CopyToAsync(original);
        }
        finally { ctx.Response.Body = original; }
    }
}