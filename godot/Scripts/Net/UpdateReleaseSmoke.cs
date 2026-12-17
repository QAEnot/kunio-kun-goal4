using System;
using System.Diagnostics;
using System.IO;
using Godot;
using Kunio.Client.Boot;
using Kunio.Client.Ui;
using Kunio.Game.Net.Client;
using Kunio.Game.Net.Messages;

namespace Kunio.Client.Net;

/// <summary>
/// E30.p: test-only driver of <c>scripts/Test-UpdateRelease.ps1</c> (two release builds of different game versions over real UDP).
/// Off unless the environment variable <see cref="Variable"/> is set; nothing of a normal start reads it. The script starts the old
/// build's client with <c>-- --no-redirect --join 127.0.0.1:&lt;port&gt;</c>; the variable says what the smoke does:
/// <list type="bullet">
/// <item><c>accept</c>: the join screen of <c>--join</c> types <c>KUNIO_SMOKE_UPDATE_KEY</c> and joins; the offer dialog's Скачать (every
/// component ticked, as offered); once staged it waits for <c>&lt;out&gt;/restart.go</c> (the script checks the staging folder first) and
/// presses Перезапустить в версии X. The client the updater starts (same environment) types the key again, joins and, with no offer
/// within 3 s, reports and quits.</item>
/// <item><c>decline</c>: joins as a spectator (Смотреть), declines the offer (UpdateChoice 0), watches 5 s, reports and quits.</item>
/// <item><c>boot</c>: the client that runs after the boot's redirect check reports its version and quits (the root's start).</item>
/// </list>
/// Reports: <c>KUNIO UPDATE SMOKE &lt;line&gt;</c> on stdout and appended to <c>&lt;KUNIO_SMOKE_UPDATE_OUT&gt;/smoke-&lt;pid&gt;.txt</c>;
/// screenshots (<c>e30p-*.png</c>) into the same folder.
/// </summary>
public static class UpdateReleaseSmoke
{
    public const string Variable = "KUNIO_SMOKE_UPDATE";

    private static readonly Stopwatch s_watch = Stopwatch.StartNew();
    private static long s_lobbyAt = -1, s_acceptAt = -1, s_firstChunkAt = -1, s_lastChunkAt = -1, s_stagedAt = -1, s_declinedAt = -1;
    private static long s_received;
    private static readonly System.Collections.Generic.List<long> s_perSecond = new();   // deflated KiB received by the end of each second
    private static readonly System.Collections.Generic.List<string> s_windows = new();   // E30.s: requests in flight / the window then
    private static bool s_offerShot, s_downloadShot, s_stagedShot, s_restarted, s_done;

    /// <summary>accept, decline, boot; null: off.</summary>
    public static string? Mode => System.Environment.GetEnvironmentVariable(Variable) is { Length: > 0 } m ? m : null;

    public static bool On => Mode != null;

    private static string? Out => System.Environment.GetEnvironmentVariable("KUNIO_SMOKE_UPDATE_OUT");

    /// <summary>The room key the join screen types.</summary>
    public static string Key => System.Environment.GetEnvironmentVariable("KUNIO_SMOKE_UPDATE_KEY") ?? "";

    public static void Report(string line)
    {
        line = $"{Hello.CurrentGameVersion} {line}";
        GD.Print("KUNIO UPDATE SMOKE " + line);
        if (Out is { } dir)
        {
            Directory.CreateDirectory(dir);
            File.AppendAllText(Path.Combine(dir, $"smoke-{System.Environment.ProcessId}.txt"),
                $"{DateTime.Now:HH:mm:ss.fff} {line}\n");
        }
    }

    public static void Shot(UiScreenView? view, string name)
    {
        if (Out is not { } dir || view == null || !view.IsNodeReady()) return;
        Directory.CreateDirectory(dir);
        view.Redraw();
        view.SavePng(Path.Combine(dir, name));
        Report($"screenshot {name}");
    }

    private static string Where => $"exe={OS.GetExecutablePath()} redirected={(VersionLauncher.Redirected ? 1 : 0)} " +
        $"args=[{string.Join(' ', VersionLauncher.Args)}]";

    /// <summary>At boot, after the redirect check: in <c>boot</c> mode reports this (the redirect's target) and quits (true).</summary>
    public static bool Boot(SceneTree tree)
    {
        if (Mode != "boot") return false;
        Report($"boot {Where}");
        tree.Quit();
        return true;
    }

    /// <summary>The join screen of <c>--join</c> opened (its picture drawn): what it shows, before the key is typed.</summary>
    public static void JoinShown(UiScreenView view)
    {
        Report($"join screen {Where}");
        Shot(view, $"e30p-join-{Hello.CurrentGameVersion}.png");
    }

    /// <summary>Every lobby frame: the offer, the download, the restart (accept) or the decline (decline).</summary>
    public static void Lobby(NetClient client, UpdateFlow? update, UiScreenView? overlay, UiScreenView? dialog, Action<string> choose)
    {
        if (s_done) return;
        long now = s_watch.ElapsedMilliseconds;
        if (s_lobbyAt < 0) s_lobbyAt = now;
        string? mode = Mode;
        if (update == null)
        {
            if (client.Lobby == null || now - s_lobbyAt < 3000) return;
            if (mode == "accept") Finish($"joined without an offer: stage={client.Stage} spectator={client.IsSpectator} human={client.HumanNumber} " +
                $"phase={client.Lobby.Phase} address={NetSession.JoinedAddress}", overlay, $"e30p-room-{Hello.CurrentGameVersion}.png", 0);
            else Finish("no offer within 3 s", overlay, null, 1);
            return;
        }
        switch (update.Now)
        {
            case UpdateFlow.Step.Offered when !s_offerShot && dialog is { } d && d.IsNodeReady():
                var sizes = update.Sizes();                                       // E30.r: the real size first (5 s at most)
                if (sizes == null && now - s_lobbyAt < 5000) return;
                s_offerShot = true;
                var names = new System.Collections.Generic.List<string>();
                for (int i = 0; i < update.Offer.Packages.Count; i++)
                {
                    PackageOffer p = update.Offer.Packages[i];
                    names.Add($"{p.Name} {p.Version} {p.Size} B{(update.Ticked(i) ? " ticked" : "")}{(update.IsPresent(i) ? " present" : "")}");
                }
                Report($"offer {update.Offer.GameVersion} (protocol {update.Offer.Protocol}, simulation {update.Offer.SimulationVersion}, " +
                    $"optional {update.Optional}, can watch fully {update.Offer.CanWatchFully}): {string.Join("; ", names)}");
                Report(sizes == null ? "estimate none: " + update.Estimate?.Error
                    : $"estimate after {now - s_lobbyAt} ms: {System.Linq.Enumerable.Sum(sizes.Values)} B ({string.Join(", ", sizes)})");
                Shot(d, "e30p-offer.png");
                if (mode == "accept") { s_acceptAt = now; choose("get"); }
                else choose("decline");
                break;
            case UpdateFlow.Step.Downloading when update.Downloader is { } dl:
                while ((s_perSecond.Count + 1) * 1000L <= now - s_acceptAt) { s_perSecond.Add(dl.Received / 1024); s_windows.Add($"{dl.InFlight}/{dl.WindowSize}"); }
                if (dl.Received != s_received)
                {
                    s_received = dl.Received;
                    if (s_firstChunkAt < 0) s_firstChunkAt = now;
                    s_lastChunkAt = now;
                }
                if (!s_downloadShot && overlay != null && overlay.IsNodeReady() && dl.Progress.Total > 0 && dl.Progress.Done * 3 > dl.Progress.Total)
                {
                    s_downloadShot = true;
                    Shot(overlay, "e30p-download.png");
                }
                break;
            case UpdateFlow.Step.Staged when update.Downloader is { } dl:
                if (s_stagedAt < 0)
                {
                    s_stagedAt = now;
                    if (dl.Received != s_received) { s_received = dl.Received; s_lastChunkAt = now; }
                    long transfer = s_lastChunkAt - s_acceptAt;
                    Report($"staged {update.Version}: received {dl.Received} deflated bytes, reused {dl.Reused} bytes from disk, resumed {dl.Resumed}, " +
                        $"requests {dl.Requests}, resent {dl.Resent}, duplicates {dl.Duplicates}; first chunk {s_firstChunkAt - s_acceptAt} ms, " +
                        $"last chunk {transfer} ms, staged {s_stagedAt - s_acceptAt} ms after the choice; " +
                        $"KiB by second [{string.Join(' ', s_perSecond)}]; in flight by second [{string.Join(' ', s_windows)}]; rate {(transfer > 0 ? dl.Received / 1048.576 / transfer : 0):0.00} MiB/s; staging {dl.StagingDir}");
                }
                if (!s_stagedShot && dialog is { } sd && sd.IsNodeReady())
                {
                    s_stagedShot = true;
                    Shot(sd, "e30p-staged.png");
                }
                if (s_stagedShot && !s_restarted && Out is { } dir && File.Exists(Path.Combine(dir, "restart.go")))
                {
                    s_restarted = true;
                    Report($"restart: present {update.Present?.Manifest.Version} staged={update.Present?.Staged} address={NetSession.JoinedAddress}");
                    choose("restart");
                }
                break;
            case UpdateFlow.Step.Failed:
                Finish($"download failed: {update.Downloader?.Error} (stalled {update.Downloader?.Stalled})", dialog, "e30p-failed.png", 1);
                break;
            case UpdateFlow.Step.Declined:
                if (s_declinedAt < 0) s_declinedAt = now;
                if (now - s_declinedAt >= 5000)
                    Finish($"declined, watching 5 s: stage={client.Stage} spectator={client.IsSpectator} human={client.HumanNumber} " +
                        $"phase={client.Lobby?.Phase} players={client.Players?.Entries.Count}", overlay, "e30p-declined.png", 0);
                break;
        }
    }

    private static void Finish(string line, UiScreenView? view, string? shot, int code)
    {
        s_done = true;
        if (shot != null) Shot(view, shot);
        Report((code == 0 ? "done " : "FAILED ") + line);
        NetSession.Leave();
        (Engine.GetMainLoop() as SceneTree)?.Quit(code);
    }
}
