using System.Text.Json;
using Kunio.Game.Net.Server;
using Kunio.Game.Net.Server.Admin;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Kunio.Game.Server.Admin;

/// <summary>
/// E29.f (docs/ADMIN.md §5): the action endpoints. Each one parses its body on the HTTP thread, then runs on the loop thread
/// through <see cref="AdminQueue"/>; the room's answer becomes the HTTP status: "" 200, "invalid: …" 400, no such player, slot or
/// ban 404, anything else refused now 409 (codes <c>kitClash</c>, <c>notPaused</c>, <c>noAllowlist</c>, <c>refused</c>), the loop's
/// silence 503 <c>timeout</c>. A refused action is logged as <c>admin: &lt;method&gt; &lt;path&gt; refused: &lt;why&gt;</c>.
/// </summary>
public sealed partial class AdminHost
{
    /// <summary>One action: what runs on the loop thread, and the extra answer fields it may set there.</summary>
    private sealed class Call
    {
        public Call(Func<ServerCore, string> apply) => Apply = apply;
        public Func<ServerCore, string> Apply { get; }
        public Action<Utf8JsonWriter>? Extra { get; set; }
    }

    private void Actions(IEndpointRouteBuilder app)
    {
        app.MapPost("/api/players/{id:int}/kick", (HttpContext ctx, int id) =>
            Do(ctx, b => new Call(core => core.Admin(AdminAction.Kick(id, Text(b, "reason") ?? "")))));
        app.MapPost("/api/players/{id:int}/host", (HttpContext ctx, int id) => Do(ctx, _ => new Call(core => core.Admin(AdminAction.SetHost(id)))));
        app.MapPost("/api/players/{id:int}/captain", (HttpContext ctx, int id) =>
            Do(ctx, b => new Call(core => core.Admin(AdminAction.SetCaptain(id, Int(b, "side") ?? -1)))));
        app.MapPost("/api/players/{id:int}/to-list", (HttpContext ctx, int id) => Do(ctx, _ => new Call(core => core.Admin(AdminAction.ToList(id)))));
        app.MapPost("/api/slots/{number:int}/free", (HttpContext ctx, int number) =>
            Do(ctx, _ => new Call(core => core.Admin(AdminAction.FreeSlot(number)))));

        app.MapPut("/api/room/settings", (HttpContext ctx) => Do(ctx, b => new Call(core =>
        {
            var settings = AdminSettings.Apply(core.Lobby.Config, b);                   // the current config, on the loop thread
            return _live != null ? _live.ChangeSettings(core, settings) : core.Admin(AdminAction.ChangeSettings(settings));
        })));
        app.MapPost("/api/room/reset-draft", (HttpContext ctx) => Do(ctx, _ => new Call(core => core.Admin(AdminAction.ResetDraft()))));
        app.MapPost("/api/room/force-start", (HttpContext ctx) => Do(ctx, _ => new Call(core => core.Admin(AdminAction.ForceStart()))));
        app.MapPost("/api/room/abort-match", (HttpContext ctx) => Do(ctx, _ => new Call(core => core.Admin(AdminAction.AbortMatch()))));
        app.MapPost("/api/room/next-game", (HttpContext ctx) =>
            Do(ctx, b => new Call(core => core.Admin(AdminAction.NextGame(Bool(b, "newSeries") ?? false)))));
        app.MapPost("/api/room/release-pause", (HttpContext ctx) => Do(ctx, _ => new Call(core => core.Admin(AdminAction.ReleasePause()))));
        app.MapPost("/api/room/end-break", (HttpContext ctx) => Do(ctx, _ => new Call(core => core.Admin(AdminAction.EndBreak()))));

        app.MapPost("/api/notice", (HttpContext ctx) => Do(ctx, b =>                  // E29.i
        {
            string text = Text(b, "text") ?? "";
            if (text.Trim().Length == 0) throw new ArgumentException("'text' is needed");
            if (System.Text.Encoding.UTF8.GetByteCount(text) > Kunio.Game.Net.Messages.ServerNotice.MaxTextBytes)
                throw new ArgumentException($"'text' is at most {Kunio.Game.Net.Messages.ServerNotice.MaxTextBytes} UTF-8 bytes");
            return new Call(core =>
            {
                core.Notice(Kunio.Game.Net.Messages.NoticeKind.Info, 0, text);
                return "";
            });
        }));
        app.MapPost("/api/shutdown", (HttpContext ctx) => Do(ctx, b =>
        {
            int seconds = Int(b, "seconds") ?? 60;
            return new Call(core => Countdown.Start(core, Kunio.Game.Net.Messages.NoticeKind.Shutdown, seconds));
        }));
        app.MapDelete("/api/shutdown", (HttpContext ctx) => Do(ctx, _ => new Call(core => Countdown.Cancel(core))));
        app.MapPost("/api/room/restart", (HttpContext ctx) => Do(ctx, b =>
        {
            int seconds = Int(b, "seconds") ?? 60;
            return new Call(core => Countdown.Start(core, Kunio.Game.Net.Messages.NoticeKind.Restart, seconds));
        }));

        if (_live is not LiveConfig live) return;
        app.MapPut("/api/room", (HttpContext ctx) => Do(ctx, b =>
        {
            string? name = Text(b, "name");
            bool? locked = Bool(b, "locked");
            int? max = Int(b, "maxPlayers");
            return new Call(core => live.SetRoom(core, name, locked, max));
        }));
        app.MapPost("/api/room/key", (HttpContext ctx) => Do(ctx, b =>
        {
            string key = Text(b, "key") ?? throw new ArgumentException("'key' is needed");
            return new Call(core => live.RotateKey(core, key));
        }));

        app.MapGet("/api/bans", (HttpContext ctx) => Json(ctx, 200, AdminJson.Bans(live.Bans)));
        app.MapPost("/api/bans", (HttpContext ctx) => Do(ctx, b =>
        {
            int? minutes = Int(b, "minutes");
            if (minutes is < 1) throw new ArgumentException("'minutes' is at least 1");
            DateTime? expires = minutes is int m ? DateTime.UtcNow.AddMinutes(m) : null;
            if (!Banlist.TryMake(Text(b, "kind") ?? "", Text(b, "value") ?? "", expires, Text(b, "reason") ?? "", out Ban? ban, out string why))
                throw new ArgumentException(why);
            Call call = null!;
            call = new Call(core =>
            {
                string result = live.AddBan(core, ban!, out int id, out List<int> kicked);
                call.Extra = w =>
                {
                    w.WriteNumber("id", id);
                    AdminJson.Ids(w, "kicked", kicked);
                };
                return result;
            });
            return call;
        }));
        app.MapDelete("/api/bans/{id:int}", (HttpContext ctx, int id) => Do(ctx, _ => new Call(_ => live.RemoveBan(id))));

        app.MapGet("/api/allowlist", (HttpContext ctx) => Json(ctx, 200, AdminJson.Allowlist(live.AllowFile != null, live.AllowlistLines())));
        app.MapPut("/api/allowlist", (HttpContext ctx) => Do(ctx, b =>
        {
            if (!b.TryGetProperty("lines", out JsonElement l) || l.ValueKind != JsonValueKind.Array) throw new ArgumentException("'lines' is a list");
            string[] lines = l.EnumerateArray().Select(e => e.ValueKind == JsonValueKind.String ? e.GetString()! : throw new ArgumentException("a line is text")).ToArray();
            Call call = null!;
            call = new Call(core =>
            {
                string result = live.SetAllowlist(core, lines, out List<int> notCovered);
                call.Extra = w => AdminJson.Ids(w, "notCovered", notCovered);
                return result;
            });
            return call;
        }));
        app.MapDelete("/api/state", (HttpContext ctx) => Do(ctx, _ => new Call(_ => live.ResetState())));
    }

    private async Task Do(HttpContext ctx, Func<JsonElement, Call> make)
    {
        Call call;
        try
        {
            JsonElement body = await Body(ctx);
            call = make(body);
        }
        catch (Exception e) when (e is JsonException or ArgumentException)
        {
            await Error(ctx, 400, "invalid", e is JsonException ? "The body is not JSON." : e.Message);
            return;
        }

        string? why = await Queue.Run(call.Apply, ctx.RequestAborted);
        if (why == null)
        {
            await Error(ctx, 503, "timeout", "The server loop did not answer in 2 s; the action may still apply (see the log).");
            return;
        }

        if (why.Length == 0)
        {
            await Json(ctx, 200, AdminJson.Ok(call.Extra));
            return;
        }

        _audit?.Invoke($"admin: {ctx.Request.Method} {ctx.Request.Path} refused: {why}");
        (int status, string code) = why.StartsWith("invalid", StringComparison.Ordinal) ? (400, "invalid")
            : why is "no such player" or "no such ban" or "no kept slot" or "no countdown" ? (404, "notFound")
            : why == "kits clash" ? (409, "kitClash")
            : why == "no pause waits for its owner" ? (409, "notPaused")
            : why.StartsWith("no allowlist", StringComparison.Ordinal) ? (409, "noAllowlist")
            : (409, "refused");
        await Error(ctx, status, code, why.StartsWith("invalid: ", StringComparison.Ordinal) ? why["invalid: ".Length..] : why);
    }

    private static async Task<JsonElement> Body(HttpContext ctx)
    {
        using var reader = new StreamReader(ctx.Request.Body);
        string text = await reader.ReadToEndAsync(ctx.RequestAborted);
        if (text.Trim().Length == 0) return JsonDocument.Parse("{}").RootElement;
        JsonElement body = JsonDocument.Parse(text).RootElement.Clone();
        if (body.ValueKind != JsonValueKind.Object) throw new ArgumentException("The body is a JSON object.");
        return body;
    }

    private static string? Text(JsonElement b, string name) =>
        !b.TryGetProperty(name, out JsonElement v) || v.ValueKind == JsonValueKind.Null ? null
        : v.ValueKind == JsonValueKind.String ? v.GetString() : throw new ArgumentException($"'{name}' is text");

    private static int? Int(JsonElement b, string name) =>
        !b.TryGetProperty(name, out JsonElement v) || v.ValueKind == JsonValueKind.Null ? null
        : v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out int i) ? i : throw new ArgumentException($"'{name}' is a whole number");

    private static bool? Bool(JsonElement b, string name) =>
        !b.TryGetProperty(name, out JsonElement v) || v.ValueKind == JsonValueKind.Null ? null
        : v.ValueKind is JsonValueKind.True or JsonValueKind.False ? v.GetBoolean() : throw new ArgumentException($"'{name}' is true or false");
}
