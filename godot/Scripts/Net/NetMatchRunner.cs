using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Kunio.Client.Audio;
using Kunio.Client.Boot;
using Kunio.Client.Input;
using Kunio.Client.Loop;
using Kunio.Client.Settings;
using Kunio.Client.Ui;
using Kunio.Client.Video;
using Kunio.Game.Content.Text;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Client;
using Kunio.Game.Net.Client.Rollback;
using Kunio.Game.Net.Messages;
using Kunio.Game.Net.Server;
using Kunio.Game.Net.Simulation;

namespace Kunio.Client.Net;

/// <summary>
/// E5.m: a network match on the screen. Like <see cref="MatchRunner"/>, but the steps are the <see cref="RollbackSession"/>'s (driven by
/// <see cref="NetClient"/> and its <see cref="MatchClient"/> on the server's step clock): each step the session runs first or again is
/// tapped (<see cref="TappedNetMatch"/>), and for every step not drawn yet the picture loads the tapped state before it and runs the step
/// through its own <see cref="PpuFrameSource"/>, which queues the console frames. One frame is shown per console frame (<see cref="NesClock"/>);
/// when the queue grows past a few frames the oldest are dropped (their sound writes kept). The status line shows RTT, input delay,
/// rollbacks and held steps; a held break shows the game's locker room (<see cref="NetLockerView"/>, E25.q), then the waiting screen
/// with the wait vote (<see cref="BreakWait"/>, E5.q, E25.r). The own pad is pad 1's keys. The sound
/// follows the first simulation of each step and is put back on the corrected run's registers after a rollback (<see cref="AudioRollback"/>, E5.n).
/// <para>E30.d: a spectator (Players bit 4) sees the confirmed match with a «Зритель» badge in the top right corner; it sends no Input
/// (its <see cref="MatchClient"/> has human 0, so Start does not pause) and no commands. It may join a running match: the server's Start
/// and State build it as a reconnect does (<see cref="NetClient"/>).</para>
/// </summary>
public partial class NetMatchRunner : Node
{
    public const string ScenePath = "res://Scenes/NetMatch.tscn";
    private const int MaxQueued = 6, KeepQueued = 3, MaxStepsPerFrame = 4;

    private readonly NesClock _clock = new();
    private readonly byte[] _stepPads = new byte[4];
    private readonly List<int> _writes = new();
    private readonly byte[] _colours = new byte[PpuFrameSource.ExtraColours];
    private byte[] _indices = new byte[256 * 240];
    private byte[] _rgb = new byte[256 * 240 * 3];
    private int _width, _height;
    private PadReader _reader = null!;
    private NetClient _client = null!;
    private TappedNetMatch _tap = null!;
    private PpuFrameSource _picture = null!;
    private MatchConfig _config = null!;
    private NesPalette? _palette;
    private ApuPlayer? _audio;
    private readonly AudioRollback _rollbackAudio = new();
    private Image? _image;
    private ImageTexture? _texture;
    private TextureRect _screen = null!;
    private ColorRect? _backdrop;
    private Label _status = null!;
    private Label? _badge;
    private UiScreenView? _breakView;
    private BreakScreen _breakShown;
    private bool? _vote;
    private NetWishes? _breakWishes;
    private BreakScreen _breakOpen = BreakScreen.Locker;                        // the captain's screen: the locker room or one it opened
    private Strings _text = null!;
    private int _drawn;
    private long _elapsedUsec, _shownFrames, _droppedFrames, _quietSteps;
    private bool _leaving;

    public override void _Ready()
    {
        _screen = GetNode<TextureRect>("%Screen");
        _status = GetNode<Label>("%Status");
        Kunio.Client.Audio.MenuMusic.Stop();
        ClientSettings settings = new SettingsStore().Load();
        _text = ClientText.For(settings);
        if (NetSession.Client is not { Match: not null, LastStart: not null } client || NetSession.Tap is not { } tap || KunioSession.Prg is null || KunioSession.Chr is null)
        {
            GD.PrintErr("NetMatch: no running network match");
            GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, LobbyScreen.ScenePath);
            _leaving = true;
            return;
        }

        _client = client;
        _tap = tap;
        AddChild(NoticeBanner.For(client, _text));                                      // E29.i
        _config = client.LastStart.Config;
        _reader = new PadReader(PadBindings.Load()) { TapBuffer = NetSession.SmokeSeconds > 0 || settings.TapBuffer };
        _reader.IgnoreHeld();
        if (KunioSession.Palette is { } palette) _palette = new NesPalette(palette);
        ClassicViewRule? view = _palette == null ? null : _config.ViewRule;
        byte[] start = tap.Inner.SaveState();
        _picture = new PpuFrameSource(KunioSession.Prg, KunioSession.Chr, start.AsSpan(0, ClassicMatch.StateSize), view);
        _picture.Rules = MatchRules.ForNetplay(_config, client.LastStart.Squad != null);
        _picture.LoadSnapshot(start);
        var stadiums = new Kunio.Game.Content.Packs.StadiumLibrary(RomPicker.ModsFolder());
        _picture.UseDesign(stadiums.For(StadiumChoice.Home(_config, client.LastStart.ModTeams)));
        _picture.UseStadium(KunioSession.Stadium);                              // E22.c: T358's stadium screens and GOAL! band
        // E27.i: the session's team records (as NetSession's ClassicNetMatch.Create), so the picture's steps run the mod teams' custom
        // supers as the session does, and their own ball art.
        _picture.Teams = KunioSession.Content?.Teams.MatchRecords(_config, KunioSession.Prg, client.LastStart.ModTeams[0], client.LastStart.ModTeams[1]);
        Kunio.Game.Presentation.Modern.OwnBallArt? ballArt = SuperBallArt.Build(KunioSession.Content?.Teams);
        _picture.UseBallArt(ballArt);
        OwnSuper = DescribeOwnSuper(_picture.Teams, ballArt);
        _picture.SetApuRegisters(tap.Inner.Match.Apu.Registers);                 // E5.n: both shadows start from the session's
        tap.Audio = _rollbackAudio;
        if (KunioSession.Palette is { } system && view != null)
        {
            if (KunioSession.Content?.Kits is { Count: > 0 } kits) _picture.UseKits(kits, system);
            if (KunioSession.Content?.SpriteSheets is { Count: > 0 } art) _picture.UseSheets(art, system);
            // E20.k: the match's kit picks from Start (the captains' and the server's for a side without humans), as offline (E20.h).
            Kunio.Game.Presentation.Modern.MatchKits matchKits = MatchKitChoice.NetKits(client.LastStart, _config);
            if (!MatchKitChoice.AllOriginal(matchKits)) _picture.SetMatchKits(matchKits, system);
            GD.Print($"NetMatch kits: {client.LastStart.Pick(0)} / {client.LastStart.Pick(1)}: {MatchKitChoice.Describe(matchKits, _config, KunioSession.Prg, system)}");
            if (KunioSession.SpriteImage is { } sprites)
            {
                _picture.UseT358Players(sprites, system);
                TeamChoice.SetNet(_config, client.LastStart.ModTeams);              // E7.x: a mod team's own art (RAM side 0 = the host's team)
                for (int side = 0; side < 2; side++) _picture.SetArtTeam(side, TeamChoice.ArtTeam(_config, _config.HostTeam ^ side));
            }
        }
        if (view != null)
        {
            _picture.Hud = ClientText.Hud(settings);
            _picture.Hud.SetSeries(_config, client.LastStart.Series);
            tap.Inner.PadHumans.CopyTo(_picture.Hud.PadHumans);
            _picture.Hud.PlayerName = ActiveName;
        }
        _drawn = client.Match.Session.Present;
        tap.Take(0);
        tap.Sync(_drawn);

        _width = _picture.Width;
        _height = _picture.Height;
        Resize(_width, _height, force: true);
        VideoApplier.Attach(settings, _screen);
        _backdrop = Kunio.Client.Video.Backdrop.Create(_screen.GetParent());     // E22.a
        _audio = new ApuPlayer { Name = "Audio" };
        _audio.Init(KunioSession.Prg, KunioSession.Content, settings.MasterVolume, DisplayServer.GetName() != "headless", KunioSession.SoundImage);
        _picture.ObserveAudio(_audio.Mix);
        _audio.Mix.MatchKey = () => client.Lobby?.MatchTrack ?? "";
        AddChild(_audio);
        client.MatchEnded += OnMatchEnded;
        SettingsOverlay.Applied += ApplyLocalOptions;
        GD.Print($"NetMatch: human {client.HumanNumber}, start step {_drawn}, view {view?.ToString() ?? "debug"}");
    }

    private void ApplyLocalOptions(ClientSettings settings)
    {
        _reader.TapBuffer = settings.TapBuffer;
        if (_picture.Hud is { } hud) hud.ShowCommentator = settings.Commentator;
    }

    public override void _ExitTree()
    {
        SettingsOverlay.Applied -= ApplyLocalOptions;
        if (_client != null) _client.MatchEnded -= OnMatchEnded;
        _picture?.Dispose();
    }

    // Called synchronously by the network picture only when a new call starts. A slot
    // can change hands during a match, and the room keeps the name of a dropped peer.
    private string? ActiveName(int human)
    {
        if (_client.Lobby is not { } lobby || _client.Players is not { } players) return null;
        int id = lobby.Slots[human - 1].PlayerId;
        if (id == 0) return null;
        foreach (PlayerEntry entry in players.Entries)
            if (entry.PlayerId == id && entry.Matches && entry.Health == 0 && !entry.Waiting && !entry.Spectator)
                return entry.Name;
        return null;
    }

    public override void _Process(double delta)
    {
        if (_leaving) return;
        long micros = (long)(delta * 1_000_000);
        _elapsedUsec += micros;
        long? due = _client.Match?.Clock.DueUnits;
        byte own = NetSession.SmokeSeconds > 0 ? NetSession.SmokePad(0) : NetDebugSmoke.OwnPad() ?? _reader.Current(0);
        NetSession.Tick(_reader.Buffer(0, own));
        if (_leaving) return;
        if (_client.Match is not { } match) { OnMatchEnded(); return; }
        // Tick polls every frame. Only a step or clock reset consumes the buffered input.
        if (match.Clock.DueUnits != due || match.Session.InHeldBreak) _reader.ClearTaps();

        DrawNewSteps(match.Session);
        int frames = _clock.Advance(micros);
        bool shown = false;
        for (int i = 0; i < frames; i++)
        {
            if (_picture.Queued > MaxQueued)
            {
                int before = _picture.Queued;
                _picture.DropOldest(KeepQueued, _writes);                       // E25.n: the oldest only, not the whole queue
                _droppedFrames += before - _picture.Queued;
                _audio!.Apply(_writes);
                _writes.Clear();
            }
            if (_picture.Queued == 0) break;
            if (_picture.TryTake(ref _indices, _writes, _colours))
            {
                shown = true;
                _shownFrames++;
            }
            _audio!.PushFrame(_writes);
        }
        if (shown) Show();
        UpdateStatus(match);
        if (NetSession.SmokeSeconds > 0) EscSmoke();
        if (NetSession.SmokeSeconds > 0 && _shownFrames >= 120) NetSmoke.JoinSpectator();   // E30.d: a spectator joins the running match
        if (NetSession.SmokeSeconds > 0 && _elapsedUsec >= (long)(NetSession.SmokeSeconds * 1e6))
        {
            if (System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS") is { } dir && _image != null)
            {
                System.IO.Directory.CreateDirectory(dir);
                _image.SavePng(System.IO.Path.Combine(dir, "e5m-netplay.png"));
            }
            NetSmoke.Finish(this, _shownFrames, _rollbackAudio.Summary);
        }
    }

    // E22.f: the settings opened over the network match (frame 60) and closed 60 frames later: the tree is not paused, the match goes on
    // and the main page offers "Покинуть комнату"; the line gets esc=runs or esc=WRONG (NetSmoke.Finish).
    private long _escAt = -1;

    private void EscSmoke()
    {
        var overlay = Kunio.Client.Boot.SettingsOverlay.Instance;
        if (overlay == null || NetSmoke.Esc != null) return;
        if (_escAt < 0 && _shownFrames >= 60)
        {
            overlay.Open();
            _escAt = _shownFrames;
            return;
        }
        if (_escAt < 0 || _shownFrames < _escAt + 60) return;
        bool ok = Kunio.Client.Boot.SettingsOverlay.IsOpen && !GetTree().Paused && overlay.View?.Menu.InRoom == true;
        if (ok && System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS") is { } dir && overlay.View is { } view)
        {
            System.IO.Directory.CreateDirectory(dir);
            view.Redraw();
            view.SavePng(System.IO.Path.Combine(dir, "e22f-esc-net.png"));
        }
        overlay.Close();
        NetSmoke.Esc = ok && !Kunio.Client.Boot.SettingsOverlay.IsOpen;
    }

    // The steps the session ran since the last frame: the newest few new ones are drawn (the picture follows the present). E25.u: every
    // other one (a rollback's re-simulations of steps drawn already, new steps past MaxStepsPerFrame) runs through the picture quietly
    // first, in the session's order, so the picture's VRAM and field layer follow the corrected run (a full upload of the field after
    // a goal that only the corrected run made left the stadium screen's tiles on the field).
    private void DrawNewSteps(RollbackSession session)
    {
        _tap.Sync(session.Present);
        _rollbackAudio.Confirm(session.ConfirmedSteps);
        int due = Math.Max(0, session.Present - _drawn);
        List<TappedNetMatch.Entry> entries = _tap.Take(int.MaxValue);
        int draw = Math.Min(Math.Min(due, MaxStepsPerFrame), entries.Count);
        _rollbackAudio.SkippedSteps += due - draw;
        if (due > 0) _drawn = session.Present;
        for (int i = 0; i < entries.Count; i++)
        {
            TappedNetMatch.Entry e = entries[i];
            _picture.LoadSnapshot(e.Before);
            try
            {
                if (i < entries.Count - draw)
                {
                    _picture.StepQuietly(PadsOf(e.Inputs));
                    _quietSteps++;
                    continue;
                }
                _rollbackAudio.Correct(_picture, e.ApuBefore);                  // E5.n: the synth follows the corrected run
                _picture.LoadSnapshot(e.Before);
                _picture.Step(PadsOf(e.Inputs));
            }
            catch (NotSupportedException ex) { GD.PrintErr("NetMatch: picture step: " + ex.Message); }
        }
    }

    /// <summary>E27.i: the custom supers of the last network match's picture and their art (<c>own-super=ok key $id art N px</c>,
    /// <c>own-super=none</c>), for the smoke.</summary>
    internal static string OwnSuper { get; private set; } = "own-super=none";

    private static string DescribeOwnSuper(Kunio.Game.Core.TeamRecord[]? teams, Kunio.Game.Presentation.Modern.OwnBallArt? art)
    {
        if (Kunio.Game.Core.Shots.SuperTable.ForTeams(teams) is not { } table || table.Supers.Count == 0) return "own-super=none";
        foreach (Kunio.Game.Core.Shots.CustomSuper super in table.Supers)
        {
            int id = table.IdOf(super.Key);
            if (art != null && art.TryLook(table, id, 0, out var pixels) && pixels.Length > 0)
                return $"own-super=ok {super.Key} ${id:X2} art {pixels.Length} px";
        }
        return $"own-super=WRONG {table.Supers.Count} supers, no art";
    }

    private ReadOnlySpan<byte> PadsOf(byte[] inputs)
    {
        if (_picture.Humans != null) return inputs;                             // an extended line-up steps 12 bytes by human number
        ReadOnlySpan<byte> padHumans = _tap.Inner.PadHumans;
        for (int i = 0; i < 4; i++) _stepPads[i] = padHumans[i] == 0 ? (byte)0 : inputs[padHumans[i] - 1];
        return _stepPads;
    }

    private void Show()
    {
        Resize(_picture.TakenWidth, _picture.TakenHeight, force: false);
        if (_palette != null)
        {
            _palette.ToRgb(_indices.AsSpan(0, _width * _height), _rgb, _picture.HasExtraColours ? _colours : null);
            _picture.PaintTakenArt(_rgb, _width, _height);                      // E27.i: a custom super's own ball art
        }
        else new Kunio.Client.Debug.DebugFrameSource().Render(_picture.Ram, _rgb);
        if (_backdrop != null)
            _backdrop.Color = _picture.TakenField || _palette == null || _picture.TakenStadium ? Backdrop.Colour
                : Backdrop.FillPillarbox(_rgb, _width, _height);
        _blankFrame = _palette != null && SceneTransition.IsBlank(_rgb, _width, _picture.TakenField);
        _image!.SetData(_width, _height, false, Image.Format.Rgb8, _rgb);
        _texture!.Update(_image);
    }

    private bool _blankFrame = true;
    internal bool BlankFrame => _blankFrame && _breakView == null;

    private void Resize(int width, int height, bool force)
    {
        if (_palette == null) (width, height) = (256, 240);
        if (!force && width == _width && height == _height) return;
        _width = width;
        _height = height;
        if (_indices.Length < width * height) _indices = new byte[width * height];
        _rgb = new byte[width * height * 3];
        _image = Image.CreateEmpty(width, height, false, Image.Format.Rgb8);
        _texture = ImageTexture.CreateFromImage(_image);
        _screen.Texture = _texture;
    }

    private void UpdateStatus(MatchClient match)
    {
        RollbackSession s = match.Session;
        string text = _text.Format("net.status", _client.Timing.Rtt, s.Delay, s.Present, s.ConfirmedSteps, s.Rollbacks, match.HeldSteps, _droppedFrames);
        _status.Text = NetSession.Relay is { } relay
            ? _text.Format("net.med.status", relay.RelayRtt < 0 ? "—" : relay.RelayRtt.ToString(), _client.Timing.Rtt,
                s.Rollbacks, relay.LateInputs)
            : text;
        GetWindow().Title = "Kunio — " + text;
        ShowBreak(s.InHeldBreak);
        ShowBadge(_client.IsSpectator);
    }

    // E30.d: «Зритель» in the top right corner while this client watches (a spectator may move into the list during the match).
    private void ShowBadge(bool spectator)
    {
        if (!spectator)
        {
            _badge?.QueueFree();
            _badge = null;
            return;
        }
        if (_badge == null)
        {
            _badge = new Label
            {
                Text = _text["net.spectator_badge"],
                AnchorLeft = 1, AnchorRight = 1,
                OffsetLeft = -200, OffsetRight = -8, OffsetTop = 8, OffsetBottom = 32,
                HorizontalAlignment = HorizontalAlignment.Right,
            };
            _badge.AddThemeColorOverride("font_color", new Color(1f, 0.85f, 0.2f));
            _badge.AddThemeColorOverride("font_outline_color", Colors.Black);
            _badge.AddThemeConstantOverride("outline_size", 4);
            _status.GetParent().AddChild(_badge);
            NetSession.AddLog("spectator: watching the match");
        }
    }

    private enum BreakScreen { None, Coop, Locker, Tactics, Music, Wait, Vote }

    private Button? _breakLeave;
    private int _breakHalf = 1;
    private bool _breakReady;

    // E25.q: the held break on the game's locker room (its Тактика over it) while the session waits for EndBreak; the captain's wishes
    // (line-up, ready) go out through NetWishes. E25.r: a ready captain and every other human wait on the room's info screen in the UI
    // kit (BreakWait). E30.l: while there is no vote to cast they wait on the waiting screen (BreakWait.Info) with Выйти из комнаты in
    // the corner; the vote (somebody absent) brings the info screen. The break over: the screens go, the menu tune stops, pads held now
    // are ignored.
    private void ShowBreak(bool held)
    {
        if (!held)
        {
            if (_breakView == null) return;
            _breakView.QueueFree();
            _breakView = null;
            ShowBreakLeave(false);
            _breakShown = BreakScreen.None;
            _breakWishes = null;
            _breakOpen = BreakScreen.Locker;
            _vote = null;
            _breakReady = false;
            Kunio.Client.Audio.MenuMusic.Stop();
            _reader.IgnoreHeld();
            NetSession.AddLog("break over: back to the match");
            return;
        }
        _breakWishes ??= new NetWishes(_client);
        _breakWishes.Tick(inBreak: true);
        int own = _client.HumanNumber;
        bool captain = own != 0 && _client.Lobby is { } lobby && lobby.Slots[own - 1].Captain;
        // E30.o: ready holds for the rest of the break (there is no way back): the server clears the marks when it ends the break, a
        // round trip before the session leaves it, which brought the locker room back for those frames.
        bool ready = _breakReady |= captain && _client.Lobby!.Slots[own - 1].Ready;
        BreakScreen want = !captain || ready ? (BreakWait.Votes(_client) ? BreakScreen.Vote : BreakScreen.Wait) : _breakOpen;
        if (!ready && own > 0 && _client.Lobby?.Career is { BreakOpen: true } && !BreakWait.Votes(_client))
            want = BreakScreen.Coop;
        if (want != _breakShown)
        {
            _breakView?.QueueFree();
            _breakShown = want;
            switch (want)
            {
                case BreakScreen.Coop:
                    _breakView = new CoopView { InBreak = true, ContinueMatch = () => _breakWishes.Ready = true };
                    break;
                case BreakScreen.Tactics:
                    var tactics = new NetTacticsView { Wishes = _breakWishes };
                    tactics.Close += () => _breakOpen = BreakScreen.Locker;
                    _breakView = tactics;
                    break;
                case BreakScreen.Music:
                    var music = new NetMusicView { Wishes = _breakWishes };            // E25.s
                    music.Close += () => _breakOpen = BreakScreen.Locker;
                    _breakView = music;
                    break;
                case BreakScreen.Locker:
                    int half = BreakHalf();
                    var locker = new NetLockerView { Wishes = _breakWishes, InBreak = true, Half = half };
                    locker.Open += item => _breakOpen = item == Kunio.Client.Ui.Screens.LockerRoomScreen.Item.Music ? BreakScreen.Music
                        : item == Kunio.Client.Ui.Screens.LockerRoomScreen.Item.Tactics ? BreakScreen.Tactics : BreakScreen.Locker;
                    _breakView = locker;
                    NetSession.AddLog($"half break: the locker room before half {half}");
                    break;
                case BreakScreen.Wait:                                              // E30.l: the waiting screen
                    _breakHalf = BreakHalf();
                    _breakView = NetWaiting.View(_client, NetWaiting.Kind.None, _text);
                    NetSession.AddLog("half break: waiting (waiting screen)");
                    break;
                default:
                    var wait = new RoomInfoView();
                    wait.Chosen += ChooseInBreak;
                    _breakView = wait;
                    NetSession.AddLog("half break: waiting (vote)");
                    break;
            }
            if (NetSession.SmokeSeconds > 0) _breakView!.ReadPads = false;
            AddChild(_breakView);
            ShowBreakLeave(want == BreakScreen.Wait);
        }
        if (_breakView is RoomInfoView { Screen: not null } info) BreakWait.Fill(info.Info, _client, _text, _vote);
        if (_breakView is Kunio.Client.Ui.Screens.WaitingView waiting) waiting.Info = BreakWait.Info(_client, _text, _breakHalf);
    }

    // The half after the break, as offline (MatchRunner.HoldBreak).
    private int BreakHalf() => Math.Clamp(_tap.Inner.Match.Ram[0x559] + 1, 1, 4);

    // E30.l: Выйти из комнаты in the top left corner of the break's waiting screen (the status line is at the bottom, the badge top right).
    private void ShowBreakLeave(bool show)
    {
        if (!show)
        {
            _breakLeave?.QueueFree();
            _breakLeave = null;
            return;
        }
        if (_breakLeave == null)
        {
            _breakLeave = new Button { Text = _text["net.leave_room"], Position = new Vector2(8, 8) };
            _breakLeave.Pressed += () => ChooseInBreak(BreakWait.Leave);
            AddChild(_breakLeave);
        }
        MoveChild(_breakLeave, -1);
    }

    private void ChooseInBreak(string id)
    {
        switch (id)
        {
            case BreakWait.Vote:
                _vote = _vote != false ? false : true;                              // the first vote is "go on": waiting is the default
                _client.Command(MatchCommands.BreakVote(wait: _vote.Value));
                NetSession.AddLog($"break vote: {(_vote.Value ? "wait" : "go on")}");
                break;
            case BreakWait.Leave:
                _leaving = true;
                Kunio.Client.Audio.MenuMusic.Stop();
                NetSession.Leave();
                GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, JoinScreen.ScenePath);
                break;
        }
    }

    private void OnMatchEnded()
    {
        if (_leaving) return;
        _leaving = true;
        GD.Print($"NetMatch: the match ended ({_client.Stage}, {_client.CloseText ?? "lobby"})");
        if (NetSession.SmokeSeconds > 0) { NetSmoke.Finish(this, _shownFrames, _rollbackAudio.Summary); return; }
        GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, LobbyScreen.ScenePath);
    }

    // E22.f: Esc no longer leaves the room at once: it opens the settings (SettingsOverlay), whose "Покинуть комнату" leaves.
}
