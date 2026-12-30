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
/// on overflow the queue favours distinct steps and keeps their sound writes. The status line shows RTT, input delay,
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

    private readonly NesClock _clock = new();
    private readonly List<int> _writes = new();
    private MatchDisplay _display = null!;
    private PadReader _reader = null!;
    private NetClient _client = null!;
    private TappedNetMatch _tap = null!;
    private PpuFrameSource _picture = null!;
    private MatchConfig _config = null!;
    private ApuPlayer? _audio;
    private AudioRollback _rollbackAudio = null!;
    private Label _status = null!;
    private Label? _badge;
    private PingSidebar _pings = null!;
    private UiScreenView? _breakView;
    private BreakScreen _breakShown;
    private bool? _vote;
    private NetWishes? _breakWishes;
    private BreakScreen _breakOpen = BreakScreen.Locker;                        // the captain's screen: the locker room or one it opened
    private Strings _text = null!;
    private NetPictureSteps _pictures = null!;
    private long _elapsedUsec, _shownFrames, _droppedFrames, _nextStatus;
    private bool _leaving;
    private bool _previousTickIdle;
    private StepTrace? _trace;
    private CallbackProfile? _timing;

    private Func<int, byte> _sample = null!;
    private readonly PauseHold _cover = new();

    public override void _Input(InputEvent e)
    {
        _trace?.Event(e);
        if (_client?.Match is { Session.Human: > 0, Session.InHeldBreak: false })
            _reader?.OnMatchInput(e, 1);
    }

    private byte SamplePad(int step)
    {
        byte pad = NetSession.SmokeSeconds > 0 ? NetSession.SmokePad(0) : NetDebugSmoke.OwnPad() ?? _reader.ReadOne(0, _tap.Inner.Match.Pause != 0);
        pad = _cover.Filter(pad);
        _trace?.Sample(step, pad);
        return pad;
    }

    public override void _Ready()
    {
        var screen = GetNode<TextureRect>("%Screen");
        _status = GetNode<Label>("%Status");
        Kunio.Client.Audio.MenuMusic.Stop();
        ClientSettings settings = new SettingsStore().Load();
        if (NetSession.SmokeSeconds > 0 && System.Environment.GetEnvironmentVariable("KUNIO_SMOKE_SMOOTH_MOTION") == "1")
            settings.SmoothMotion = true;
        _text = ClientText.For(settings);
        if (NetSession.Client is not { Match: not null, LastStart: not null } client || NetSession.Tap is not { } tap || KunioSession.Prg is null || KunioSession.Chr is null)
        {
            GD.PrintErr("NetMatch: no running network match");
            GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, LobbyScreen.ScenePath);
            _leaving = true;
            return;
        }

        _client = client;
        GetWindow().FocusExited += _cover.Interrupt;
        _tap = tap;
        _pings = PingSidebar.Attach(this, client, _text);
        AddChild(NoticeBanner.For(client, _text, _cover));                                      // E29.i
        _config = client.LastStart.Config;
        int framesPerStep = MatchRate.FramesPerStep(_config.SimulationFps);
        _rollbackAudio = new AudioRollback(framesPerStep);
        _trace = StepTrace.Open("online", _config.SimulationFps);
        _timing = CallbackProfile.Open("online", _config.SimulationFps);
        _sample = SamplePad;
        _reader = new PadReader(PadBindings.Load());
        _reader.ConfigureMatch(NetSession.SmokeSeconds > 0 || settings.TapBuffer, settings.SmoothMotion);
        _reader.IgnoreHeld();
        NesPalette? palette = KunioSession.Palette is { } colours ? new NesPalette(colours) : null;
        ClassicViewRule? view = palette == null ? null : _config.ViewRule;
        byte[] start = tap.Inner.SaveState();
        _picture = new PpuFrameSource(KunioSession.Prg, KunioSession.Chr, start.AsSpan(0, ClassicMatch.StateSize), view);
        _picture.SmoothCamera = settings.SmoothCamera;
        _picture.SmoothMotion = settings.SmoothMotion;
        _picture.Rules = MatchRules.ForNetplay(_config, client.LastStart.Squad != null);
        _picture.LoadSnapshot(start);
        if (_config.Mode == MatchMode.Minibattle && client.LastStart.Squad == null)
        {
            int reserve = (client.Match.Session.Window + RollbackSession.MaxDelay) * framesPerStep;
            HighlightSession.Room.Start(_picture, palette, client.LastStart.Series.Games + 1, settings.SeriesHighlights, reserve);
        }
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
        TeamChoice.SetNet(_config, client.LastStart.ModTeams);
        if (KunioSession.Palette is { } system && view != null)
        {
            var matchKits = MatchKitChoice.NetKits(client.LastStart, _config);
            MatchPlayerArt.Apply(_picture, _config, matchKits, system);
            GD.Print($"NetMatch kits: {client.LastStart.Pick(0)} / {client.LastStart.Pick(1)}: {MatchKitChoice.Describe(matchKits, _config, KunioSession.Prg, system)}");
        }
        if (view != null)
        {
            _picture.Hud = ClientText.Hud(settings, _config);
            _picture.Hud.SetSeries(_config, client.LastStart.Series);
            tap.Inner.PadHumans.CopyTo(_picture.Hud.PadHumans);
            _picture.Hud.PlayerName = ActiveName;
        }
        _pictures = new NetPictureSteps(tap, _picture, _rollbackAudio, client.Match.Session.Present);

        _display = new MatchDisplay(screen, settings, _picture, palette);
        _audio = new ApuPlayer { Name = "Audio" };
        _audio.Init(KunioSession.Prg, KunioSession.Content, settings.MasterVolume, DisplayServer.GetName() != "headless", KunioSession.SoundImage);
        // Checkpoint recovery runs on the main thread. Limit its history to the
        // base prediction window (12 console frames at each rate), excluding input delay.
        _audio.Mix.EnableEffectHistory(client.Match.Session.Window * framesPerStep);
        _picture.ObserveAudio(_audio.Mix);
        _picture.AudioQueued = _rollbackAudio.Queued;
        if (NetSession.SmokeSeconds > 0)
        {
            _rollbackAudio.Output = new AudioOutputProbe();
            _audio.Mix.RecoveryDecision = _rollbackAudio.Output.RecoveryDecision;
        }
        _audio.Mix.MatchKey = () => client.Lobby?.MatchTrack ?? "";
        AddChild(_audio);
        client.MatchEnded += OnMatchEnded;
        SettingsOverlay.Applied += ApplyLocalOptions;
        GD.Print($"NetMatch: human {client.HumanNumber}, start step {_pictures.Drawn}, view {view?.ToString() ?? "debug"}");
    }

    private void ApplyLocalOptions(ClientSettings settings)
    {
        _reader.ConfigureMatch(settings.TapBuffer, settings.SmoothMotion);
        _picture.SmoothMotion = settings.SmoothMotion;
        _picture.SmoothCamera = settings.SmoothCamera;
        if (_picture.Hud is { } hud) hud.ShowCommentator = settings.Commentator;
    }

    public override void _ExitTree()
    {
        if (_timing != null) GD.Print(_timing.Report());
        _trace?.Report(_clock.Dropped, _picture.Queued + _picture.WaitingForDisplay);
        _display?.Dispose();
        SettingsOverlay.Applied -= ApplyLocalOptions;
        if (_client != null)
        {
            GetWindow().FocusExited -= _cover.Interrupt;
            _client.MatchEnded -= OnMatchEnded;
        }
        _picture?.Dispose();
        if (_discardGame > 0) HighlightSession.Room.DiscardGame(_discardGame);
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

    private void CheckCover()
    {
        if (_client.Match is not { Session: { Human: > 0, InHeldBreak: false, Stuck: false } session }
            || _client.IsSpectator || _client.Players == null || NetSession.SmokeSeconds > 0)
        {
            _cover.Interrupt();
            return;
        }
        byte pause = _tap.Inner.Match.Pause;
        if (pause == 0)
        {
            if (_cover.Capturing) _cover.Update(NetSession.Now, session.Human, -1, false, false, _reader.Current(0));
            else if (_cover.Available) _cover.Interrupt();
            return;
        }
        int human = session.Human;
        int obj = session.Match.PositionOf(human);
        bool active = false;
        foreach (var player in _client.Players.Entries)
            if (player.PlayerId == _client.PlayerId && player.Health == 0 && !player.Spectator && !player.Waiting)
                active = true;
        bool blocked = !GetWindow().HasFocus() || PadReader.Blocked || RoomChatOverlay.Active || SettingsOverlay.IsOpen
            || !active || obj < 0 || session.Match.HumanAt(obj) != human;
        var request = _cover.Update(NetSession.Now, human, obj, PauseFlow.Digit(pause) == 0,
            blocked, _reader.Current(0));
        if (request != null) _client.Command(request);
    }

    public override void _Process(double delta)
    {
        if (_leaving) return;
        long micros = (long)(delta * 1_000_000);
        _timing?.Begin(micros, _client.Match?.Session.Present ?? -1, _client.Match?.Session.InHeldBreak == true);
        _elapsedUsec += micros;
        if (_client.Match is { Session.Human: > 0, Session.InHeldBreak: false })
        {
            if (_reader.TapBuffer) _reader.Buffer(0, _reader.Current(0));
        }
        else _reader.ClearTaps();
        CheckCover();
        _timing?.Mark(CallbackProfile.Phase.Input);
        NetSession.Tick(0, _sample, _timing);
        if (_leaving) return;
        if (_client.Match is not { } match) { OnMatchEnded(); return; }
        if (match.Session.InHeldBreak) _reader.ClearTaps();

        _trace?.Advance(Math.Max(0, match.Session.Present - _pictures.Drawn), match.Session.ResimulatedSteps, match.HeldSteps);
        _pictures.DrawNewSteps(match.Session, _elapsedUsec, _trace);
        _picture.ConfirmGoals(match.Session.ConfirmedSteps);
        _timing?.Mark(CallbackProfile.Phase.Draw);
        int frames = _clock.Advance(micros);
        bool spare = frames == 1 && _previousTickIdle && _clock.FitsBeforeNextFrame(micros);
        _previousTickIdle = frames == 0;
        int dropped = _picture.TrimNetworkBurst(frames, _writes, spare);
        _trace?.NetworkQueue(_picture.Queued, frames, dropped, micros, _rollbackAudio.SkippedSteps,
            match.Timing.StepPeriodScale, _clock.Dropped);
        _droppedFrames += dropped;
        for (int i = 0; i < frames; i++)
        {
            if (!_picture.ConsumeFrame(_writes)) break;
            _shownFrames++;
            _audio!.PushFrame(_writes);
            _rollbackAudio.Output?.Rendered(_writes, _audio.Mix.UsesCombinedApu, _audio.Mix.MatchPaused, _audio.Mix.ResumedEffects);
        }
        _timing?.Mark(CallbackProfile.Phase.Audio);
        bool presented = _display.Present(recovering: dropped != 0, idleNetworkTick: frames == 0);
        _timing?.Mark(CallbackProfile.Phase.Present);
        if (presented && _trace != null)
        {
            _trace.Upload(_picture, _elapsedUsec);
            _timing?.Mark(CallbackProfile.Phase.Smoke);
        }
        // The break and spectator UI must still respond on every callback.
        ShowBreak(match.Session.InHeldBreak);
        ShowBadge(_client.IsSpectator);
        if (_elapsedUsec >= _nextStatus)
        {
            _nextStatus = _elapsedUsec + 250_000;
            UpdateStatus(match);
        }
        _timing?.Mark(CallbackProfile.Phase.Ui);
        if (NetSession.SmokeSeconds > 0)
        {
            NetSmoke.CheckPingSidebar(_pings, _shownFrames);
            EscSmoke();
        }
        if (NetSession.SmokeSeconds > 0 && _shownFrames >= 120) NetSmoke.JoinSpectator();   // E30.d: a spectator joins the running match
        _timing?.End(CallbackProfile.Phase.Smoke);
        if (NetSession.SmokeSeconds > 0 && _elapsedUsec >= (long)(NetSession.SmokeSeconds * 1e6))
        {
            if (System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS") is { } dir)
            {
                System.IO.Directory.CreateDirectory(dir);
                _display.Picture.SavePng(System.IO.Path.Combine(dir, "e5m-netplay.png"));
            }
            NetSmoke.Finish(this, _shownFrames, _rollbackAudio.Summary + $" smoothed_frames={_picture.CorrectedPictures}");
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
        if (overlay.View is { } options)
        {
            // Exercise the same live update used by SettingsOverlay.Applied without
            // changing the saved file or the mode chosen for the remainder of this test.
            ClientSettings local = options.Settings.Clone();
            bool wasSmooth = _picture.SmoothMotion, wasBuffered = _reader.TapBuffer;
            local.TapBuffer = false;
            foreach (bool smooth in new[] { false, true })
            {
                local.SmoothMotion = smooth;
                ApplyLocalOptions(local);
                ok &= _picture.SmoothMotion == smooth && _reader.TapBuffer == smooth;
            }
            local.SmoothMotion = wasSmooth;
            local.TapBuffer = wasBuffered;
            ApplyLocalOptions(local);
            GD.Print($"KUNIO SMOKE MOTION online smooth={_picture.SmoothMotion} switched={ok}");
        }
        overlay.Close();
        NetSmoke.Esc = ok && !Kunio.Client.Boot.SettingsOverlay.IsOpen;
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

    internal bool BlankFrame => (_display?.Blank ?? true) && _breakView == null;

    private void UpdateStatus(MatchClient match)
    {
        RollbackSession s = match.Session;
        string text = _text.Format("net.status", _client.Timing.Rtt, s.Delay, s.Present, s.ConfirmedSteps, s.Rollbacks, match.HeldSteps, _droppedFrames);
        _status.Text = NetSession.Relay is { } relay
            ? _text.Format("net.med.status", relay.RelayRtt < 0 ? "—" : relay.RelayRtt.ToString(), _client.Timing.Rtt,
                s.Rollbacks, relay.LateInputs)
            : text;
        GetWindow().Title = "Kunio — " + text;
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

    private GameButton? _breakLeave;
    private int _breakHalf = 1;
    private bool _breakReady, _breakCaptain;

    // A held break keeps the captain's locker visible to teammates. Spectators wait.
    // The existing absence vote and cooperative career screens take priority.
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
            _client.ClearPreview();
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
        if (captain != _breakCaptain)
        {
            _breakCaptain = captain;
            _breakReady = false;
            _breakShown = BreakScreen.None;
            _breakOpen = BreakScreen.Locker;
        }
        // E30.o: ready holds for the rest of the break (there is no way back): the server clears the marks when it ends the break, a
        // round trip before the session leaves it, which brought the locker room back for those frames.
        bool ready = _breakReady |= captain && _client.Lobby!.Slots[own - 1].Ready;
        bool follow = !captain && own > 0;
        BreakScreen want = captain && !ready ? _breakOpen
            : BreakWait.Votes(_client) ? BreakScreen.Vote
            : own == 0 ? BreakScreen.Wait
            : !follow ? BreakScreen.Locker
            : _client.Preview?.Page switch
            {
                LockerPage.Music => BreakScreen.Music,
                LockerPage.Tactics => BreakScreen.Tactics,
                _ => BreakScreen.Locker,
            };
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
                    MenuMusic.Want(this, MenuMusic.Menu, Soundtrack.Assigned("break"));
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
            if (NetSession.SmokeSeconds > 0 || (follow || ready) && want is BreakScreen.Locker or BreakScreen.Tactics or BreakScreen.Music)
                _breakView!.ReadPads = false;
            AddChild(_breakView);
            if (follow && want == BreakScreen.Locker) MenuMusic.Want(this, MenuMusic.Menu, Soundtrack.Assigned("break"));
            ShowBreakLeave(want == BreakScreen.Wait || follow && want is BreakScreen.Locker or BreakScreen.Tactics or BreakScreen.Music);
        }
        if (want is BreakScreen.Locker or BreakScreen.Tactics or BreakScreen.Music)
        {
            if (ready) _breakView!.ReadPads = false;
            _breakWishes.Mirror.Sync(_client, _breakView!.Screen, captain);
        }
        if (_breakView is RoomInfoView { Screen: not null } info) BreakWait.Fill(info.Info, _client, _text, _vote);
        if (_breakView is Kunio.Client.Ui.Screens.WaitingView waiting) waiting.Info = BreakWait.Info(_client, _text, _breakHalf);
    }

    // The half after the break, as offline (MatchRunner.HoldBreak).
    private int BreakHalf() => Math.Clamp(new ClassicMatchState(_tap.Inner.Match.Ram).HalfIndex + 1, 1, 4);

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
            _breakLeave = new GameButton { Caption = _text["net.leave_room"], Position = new Vector2(8, 8) };
            _breakLeave.Pressed += () => ChooseInBreak(BreakWait.Leave);
            AddChild(_breakLeave);
        }
        _breakView?.ReserveTop(44);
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

    private int _discardGame;

    private void OnMatchEnded()
    {
        if (_leaving) return;
        _leaving = true;
        if (_client.Lobby is { } lobby && (lobby.EndedEarly ||
            lobby.Phase is LobbyPhase.TeamSelect or LobbyPhase.Room or LobbyPhase.Tactics) &&
            _config.Mode == MatchMode.Minibattle && lobby.Career == null)
        {
            _discardGame = lobby.Series.Games + 1;
            SettingsOverlay.Instance?.Close();
        }
        GD.Print($"NetMatch: the match ended ({_client.Stage}, {_client.CloseText ?? "lobby"})");
        if (NetSession.SmokeSeconds > 0) { NetSmoke.Finish(this, _shownFrames, _rollbackAudio.Summary + $" smoothed_frames={_picture.CorrectedPictures}"); return; }
        GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, LobbyScreen.ScenePath);
    }

    // E22.f: Esc no longer leaves the room at once: it opens the settings (SettingsOverlay), whose "Покинуть комнату" leaves.
}
