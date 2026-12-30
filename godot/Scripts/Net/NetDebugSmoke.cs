using System.Collections.Generic;
using System.Linq;
using Godot;
using Kunio.Client.Input;
using Kunio.Client.Ui;
using Kunio.Client.Ui.Screens;
using Kunio.Game.Net.Client;
using Kunio.Game.Net.Messages;

namespace Kunio.Client.Net;

/// <summary>
/// E31.e / E31.f smoke (<c>--smoke-netdebug</c>, with <c>--smoke-pack</c>; <c>--smoke-bots</c> N, default 3): the debug mode as the
/// player uses it, every step a pad press on the shown screen: the debug screen (bots at 120 ms ping, 20 ms jitter, 5 % loss), Начать,
/// the lobby's Пинг и потери (the first bot's loss one up), the draft for both captains, both teams and kits, В игру for both; the
/// control moves between the captains by itself (<see cref="NetSession.Acting"/>). Then the match runs <c>--smoke-seconds</c> (default
/// 10) with the player's pad from a <see cref="PadBot"/>. Every client's confirmed-state hashes must equal the host's, everybody must
/// have a number, the bots' names must end in <c>_b</c> and every bot must have pressed buttons: <c>KUNIO SMOKE NETDEBUG ok …</c>
/// (exit 0), else <c>KUNIO SMOKE NETDEBUG FAILED: …</c> (exit 1). Gives up after 90 s in the lobby.
/// </summary>
public partial class NetDebugSmoke : Node
{
    private const int Ping = 120, Jitter = 20, Loss = 5;
    private static PadBot? s_ownBot;
    private static readonly byte[] Released = new byte[PadBindings.Pads];
    private readonly byte[] _pads = new byte[PadBindings.Pads];
    private double _seconds;
    private int _bots;
    private long _started, _matchAt = -1, _frame;
    private string? _overlap;
    private bool _career;
    private bool _lagChanged, _draftShot, _lagShot;

    public static void Start(SceneTree tree, double seconds)
    {
        string[] args = OS.GetCmdlineUserArgs();
        int at = System.Array.IndexOf(args, "--smoke-bots");
        bool career = args.Contains("--smoke-coop");
        var settings = new DebugRoomSettings { Count = at >= 0 && at + 1 < args.Length && int.TryParse(args[at + 1], out int n) ? n : (career ? 5 : 3) };
        settings.Bots[0].Ping = Ping;
        settings.Bots[0].Jitter = Jitter;
        settings.Bots[0].Loss = Loss;
        settings.ApplyToAll();
        NetDebugScreen.Preset = settings;                                       // the developer's own settings stay untouched
        NetDebugScreen.PlayerName = "player";
        s_ownBot = new PadBot(1);
        tree.Root.CallDeferred(Node.MethodName.AddChild, new NetDebugSmoke { _career = career, _seconds = seconds, _bots = settings.Count, Name = "NetDebugSmoke" });
        tree.CallDeferred(SceneTree.MethodName.ChangeSceneToFile, NetDebugScreen.ScenePath);
    }

    /// <summary>The player's pad in the smoke's match (nobody holds one), null outside this smoke.</summary>
    public static byte? OwnPad() =>
        s_ownBot == null ? null : NetSession.Tap is { } tap && NetSession.Client?.Match is { } m ? s_ownBot.Pad(tap.Inner, m.Session.Human) : (byte)0;

    public override void _Ready() => _started = NetSession.Now;

    public override void _Process(double delta)
    {
        _frame++;
        switch (GetTree().CurrentScene)
        {
            case NetDebugScreen debug when debug.IsNodeReady() && _frame > 10:
                debug.Screen.Update(Pads(_frame % 2 == 0 ? PadBits.Start : (byte)0));
                break;
            case LobbyScreen lobby:
                Drive(lobby);
                break;
        }
        NetClient? own = NetSession.Client;
        if (_matchAt < 0 && own?.Stage == NetClientStage.Match) _matchAt = NetSession.Now;
        if (_matchAt >= 0 && NetSession.Now - _matchAt >= _seconds * 1000) Check(own);
        else if (_matchAt < 0 && NetSession.Now - _started > 90_000) Finish(false, "timeout: " + Room(own));
    }

    private byte[] Pads(byte press)
    {
        _pads[0] = press;
        return _pads;
    }

    // A press every 20th frame: longer than a bot's answer takes at 120 ms (a press on the old state could undo the last one).
    private void Drive(LobbyScreen lobby)
    {
        if (lobby.ShownView is not { } view || !view.IsNodeReady() || !NetSession.BotsPresent || NetSession.Acting is not { Lobby: { } state } act) return;
        _overlap ??= Overlap(lobby);
        if (_frame % 20 == 1) { view.Screen.Update(Released); return; }
        if (_frame % 20 != 0) return;
        if (!_lagChanged && view is NetDraftView) { lobby.OpenLag(); return; }
        if (_career && view is NetDraftView && state.Career == null) { view.Screen.Update(Pads(PadBits.Select)); return; }
        if (_career && !_draftShot && view is CoopView && state.Career != null)
        {
            _draftShot = true;
            Shot(view, "coop-draft.png");
        }
        byte press = view switch
        {
            RoomInfoView menu when _career && menu.Info.Actions.FirstOrDefault().Id == "enterCareer" => PadBits.A,
            NetDebugLagView lag => LagPress(lag),
            CoopView => CareerPress(view, state, act.HumanNumber),
            NetDraftView draft => DraftPress(draft),
            NetRoomSettingsView => PadBits.Start,
            NetTeamSelectView teams => TeamPress(teams.TeamSelect, NetSession.SideOf(act.HumanNumber), state),
            NetLockerView => state.Slots[act.HumanNumber - 1].Ready ? (byte)0
                : view.Screen is LockerRoomScreen { Cursor: (int)LockerRoomScreen.Item.Play } ? PadBits.A : PadBits.B,
            _ => 0,
        };
        if (press != 0) view.Screen.Update(Pads(press));
    }

    // The buttons over the lobby's screens (Leave, settings, role left; the debug buttons right) fit one line of the client's default
    // window (project.godot, 1024 wide; a headless run has a 64 x 64 one, so the widths are added up).
    private static string? Overlap(LobbyScreen lobby)
    {
        Button[] buttons = lobby.GetChildren().OfType<Button>().Where(b => b.Visible && !b.IsQueuedForDeletion()).ToArray();
        float width = 8 + buttons.Sum(b => b.GetCombinedMinimumSize().X + 8);
        float window = (float)ProjectSettings.GetSetting("display/window/size/viewport_width");
        return width <= window ? null : $"{buttons.Length} buttons need {width} of {window}: {string.Join(", ", buttons.Select(b => b.Text))}";
    }

    // Two columns on (A, A: the loss), one up, B back.
    private byte LagPress(NetDebugLagView view)
    {
        if (NetSession.Bots[0].Lag!.LossPercent == Loss + 1)
        {
            if (!_lagShot) { _lagShot = true; Shot(view, "e31f-lag.png"); }
            _lagChanged = true;
            return PadBits.B;
        }
        return view.Menu.Column != 2 ? PadBits.A : PadBits.Right;
    }

    private int _careerStep;
    private byte CareerPress(UiScreenView view, LobbyState state, int number)
    {
        const byte a = PadBits.A, b = PadBits.B, down = PadBits.Down;
        // Team, profile, talk, give the first unlocked item, call, then ready.
        System.ReadOnlySpan<byte> keys = [down, a, a, a, a, down, a, a, a, b, down, down, a, a, a, b, b, PadBits.Up];
        if (_careerStep >= keys.Length) return state.Slots[number - 1].Ready ? (byte)0 : a;
        var events = state.Career!.Events;
        if (_careerStep == 4 && events.Length < 1 || _careerStep == 8 && events.Length < 2 || _careerStep == 14 && events.Length < 3)
            return 0;
        if (_careerStep == 2) Shot(view, "coop-team.png");
        if (_careerStep == 4) Shot(view, "coop-talk.png");
        if (_careerStep == 7) Shot(view, "coop-gifts.png");
        if (_careerStep == 14) Shot(view, "coop-call.png");
        return keys[_careerStep++];
    }

    private byte DraftPress(NetDraftView view)
    {
        DraftScreen s = view.Draft;
        LobbyDraft d = s.Draft;
        int side = s.OwnSide;
        if (side < 0 || d.Ready(side)) return 0;
        if (d.List.Count == 0) return NetSmoke.Go(s, DraftScreen.Column.Items, 0) ?? PadBits.A;
        if (d.Turn != side && d.Owed(side) == 0) return 0;
        if (d.Selected(side) == 0) return NetSmoke.Go(s, DraftScreen.Column.List, 0) ?? PadBits.A;
        if (!_draftShot && side == 1) { _draftShot = true; Shot(view, "e31f-draft.png"); }
        return NetSmoke.Go(s, side == 0 ? DraftScreen.Column.Left : DraftScreen.Column.Right, NetSmoke.FirstEmpty(d, side)) ?? PadBits.A;
    }

    private static byte TeamPress(TeamSelectScreen? s, int side, LobbyState lobby) => s?.StageOf(side) switch
    {
        TeamSelectScreen.KitStage.Team => lobby.Series.CanPick(side, s.Under(side)) ? PadBits.A : PadBits.Down,
        TeamSelectScreen.KitStage.Field or TeamSelectScreen.KitStage.Keeper when side == 1 && s.Kits is { } kits && kits.ShirtClashes(s.KitOf(1).For(s.StageOf(1) == TeamSelectScreen.KitStage.Keeper), lobby.Pick(0)) => PadBits.Right,
        TeamSelectScreen.KitStage.Field or TeamSelectScreen.KitStage.Keeper => PadBits.A,
        _ => 0,
    };

    private static void Shot(UiScreenView view, string file)
    {
        if (System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS") is not { } shots) return;
        System.IO.Directory.CreateDirectory(shots);
        view.Redraw();
        view.SavePng(System.IO.Path.Combine(shots, file));
    }

    // The room's state for a timeout: revision, each taken number (player, captain, ready), the teams picked, the bots.
    private static string Room(NetClient? own) => own?.Lobby is not { } l ? $"no lobby, stage {own?.Stage}"
        : $"{l.Phase} revision {l.Revision}, acting {NetSession.Acting?.Name}, slots " + string.Join(" ", l.Slots.Select((s, i) => (s, i)).Where(x => x.s.PlayerId != 0)
            .Select(x => $"{x.i + 1}:p{x.s.PlayerId}{(x.s.Captain ? "c" : "")}{(x.s.Ready ? "r" : "")}"))
        + $", teams {l.Series.Pick(0)}/{l.Series.Pick(1)}, clash {l.KitClash}, list {l.Draft.List.Count}, bots "
        + string.Join(" ", NetSession.Bots.Select(b => $"{b.Name}:{b.Client?.Stage}/{b.Client?.HumanNumber}/rev{b.Client?.Lobby?.Revision}"));

    private void Check(NetClient? own)
    {
        if (own?.Match is not { } match) { Finish(false, "the match is gone: " + Room(own)); return; }
        Dictionary<int, ulong> host;
        lock (NetSession.HostHashes) host = new Dictionary<int, ulong>(NetSession.HostHashes);
        var problems = new List<string>();
        int compared = 0;
        if (NetSession.ClientHashes.Count != _bots + 1) problems.Add($"{NetSession.ClientHashes.Count} clients");
        for (int c = 0; c < NetSession.ClientHashes.Count; c++)
        {
            Dictionary<int, ulong> hashes = NetSession.ClientHashes[c];
            int[] steps = hashes.Keys.Where(host.ContainsKey).ToArray();
            int bad = steps.Where(s => hashes[s] != host[s]).DefaultIfEmpty(-1).Min();
            if (bad >= 0) problems.Add($"client {c} step {bad}: {hashes[bad]:X16} host {host[bad]:X16}");
            if (steps.Length < 2) problems.Add($"client {c}: only {steps.Length} hashes");
            compared += steps.Length;
        }
        string[] names = own.Players?.Entries.Select(e => e.Name).ToArray() ?? System.Array.Empty<string>();
        foreach (NetSession.DebugBot bot in NetSession.Bots)
        {
            if (!bot.Name.EndsWith("_b") || !names.Contains(bot.Name)) problems.Add($"{bot.Name} not in the player list");
            if (bot.Client!.HumanNumber == 0)
            {
                if (!_career || _bots <= 5) problems.Add($"{bot.Name} does not play");
            }
            else if (bot.Pressed == 0) problems.Add($"{bot.Name} never pressed");
        }
        if (_overlap != null) problems.Add(_overlap);
        if (_career)
        {
            if (!_draftShot || own.Lobby is not { Career: { Persistent: false } } season ||
                season.Config.Humans(0) != System.Math.Min(6, _bots + 1) || season.Config.Humans(1) != 0 ||
                NetSession.Bots.Count(b => b.Client!.HumanNumber != 0) != System.Math.Min(5, _bots) ||
                season.Config.Team(0) != Kunio.Game.Core.Flow.Teams.Japan1 || season.Config.Team(1) != season.Career.Rival)
                problems.Add("unexpected career seats or campaign opponent");
        }
        else if (NetSession.ActingSwitches < 3) problems.Add($"only {NetSession.ActingSwitches} switches of control");
        string playing = string.Join(",", NetSession.Bots.Select(b => $"{b.Name}#{b.Client!.HumanNumber}:{b.Pressed}/rtt{b.Client.Timing.Rtt}"));
        string stats = $"career={_career} bots={playing} lag={Ping}/{Jitter}/{Loss} first-loss={NetSession.Bots[0].Lag!.LossPercent} switches={NetSession.ActingSwitches} "
            + $"steps={host.Keys.DefaultIfEmpty(0).Max()} compared={compared} resimulated={match.Session.ResimulatedSteps} resyncs={match.ResyncRequests}";
        Finish(problems.Count == 0, problems.Count == 0 ? stats : string.Join("; ", problems) + "; " + stats);
    }

    private void Finish(bool ok, string text)
    {
        GD.Print(ok ? $"KUNIO SMOKE NETDEBUG ok {text}" : $"KUNIO SMOKE NETDEBUG FAILED: {text}");
        SetProcess(false);
        NetSession.Leave();
        GetTree().Quit(ok ? 0 : 1);
    }
}
