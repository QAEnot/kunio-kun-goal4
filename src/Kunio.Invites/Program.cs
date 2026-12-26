using System.Security.Cryptography;
using System.Threading.RateLimiting;
using Kunio.Game.Net.Client;
using Microsoft.AspNetCore.RateLimiting;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(k => k.Limits.MaxRequestBodySize = 512);
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddFixedWindowLimiter("codes", policy =>
    {
        policy.Window = TimeSpan.FromMinutes(1);
        policy.PermitLimit = 120;
        policy.QueueLimit = 0;
        policy.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
    });
});
var app = builder.Build();
app.UseRateLimiter();
var entries = new Dictionary<string, (long Until, string Value)>();
var group = app.MapGroup("/v1").RequireRateLimiting("codes");

group.MapPost("/publish", async (HttpContext context) =>
{
    string value = await Read(context);
    if (!RoomInvite.TryParse(value, out var invite) || invite is not { Ticket: true }) return Results.BadRequest();
    lock (entries)
    {
        long now = Environment.TickCount64;
        foreach (var old in entries.Where(e => e.Value.Until <= now).Select(e => e.Key).ToArray()) entries.Remove(old);
        if (entries.Count >= 2048) return Results.StatusCode(503);
        string code;
        do
        {
            code = RandomNumberGenerator.GetString(InviteCode.Alphabet, InviteCode.Length).Insert(5, "-");
        } while (!entries.TryAdd(code, (now + 600000, value)));
        return Results.Text(code);
    }
});

group.MapPost("/resolve", async (HttpContext context) =>
{
    string? code = InviteCode.Normalize(await Read(context));
    if (code == null) return Results.BadRequest();
    lock (entries)
    {
        if (entries.TryGetValue(code, out var item) && item.Until > Environment.TickCount64)
            return Results.Text(item.Value);
        return Results.NotFound();
    }
});
app.Run();

static async Task<string> Read(HttpContext context)
{
    context.Response.Headers.CacheControl = "no-store";
    if (context.Request.ContentLength is not (>= 1 and <= 512)) return "";
    using var reader = new StreamReader(context.Request.Body);
    return await reader.ReadToEndAsync(context.RequestAborted);
}
