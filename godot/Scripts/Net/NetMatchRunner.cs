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
    private const int MaxStepsPerFrame = 4;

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
    private ClientSettings _settings = null!;
    private FillFrame? _frame;
    private Rect2I _content;

    private void FitField()
    {
        var area = GetViewport().GetVisibleRect().Size;
        var fit = VideoApplier.FillScale(Math.Max(1, (int)area.X), Math.Max(1, (int)area.Y));
        _picture.SetCanvas(fit.CanvasWidth, fit.CanvasHeight);
    }
    private Label _status = null!;
    private Label? _badge;
    private PingSidebar _pings = null!;
    private UiScreenView? _breakView;
    private BreakScreen _breakShown;
    private bool? _vote;
    private NetWishes? _breakWishes;
    private BreakScreen _breakOpen = BreakScreen.Locker;                        // the captain's screen: the locker room or one it opened
    private Strings _text = null!;
    private int _drawn;
    private long _elapsedUsec, _shownFrames, _droppedFrames, _quietSteps;
    private bool _leaving;
    private StepTrace? _trace;

    private Func<int, byte> _sample = null!;

    public override void _Input(InputEvent e)
    {
        _trace?.Event(e);
        if (_client?.Match is { Session.Human: > 0, Session.InHeldBreak: false })
            _reader?.OnMatchInput(e, 1);
    }

    private byte SamplePad(int step)
    {
        byte pad = NetSession.SmokeSeconds > 0 ? NetSession.SmokePad(0) : NetDebugSmoke.OwnPad() ?? _reader.ReadOne(0, _tap.Inner.Match.Pause != 0);
        _trace?.Sample(step, pad);
        return pad;
    }

    public override void _Ready()
    {
        _screen = GetNode<TextureRect>("%Screen");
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
        _tap = tap;
        _pings = PingSidebar.Attach(this, client, _text);
        AddChild(NoticeBanner.For(client, _text));                                      // E29.i
        _config = client.LastStart.Config;
        _trace = StepTrace.Open("online", _config.SimulationFps);
        _sample = SamplePad;
        _reader = new PadReader(PadBindings.Load());
        _reader.ConfigureMatch(NetSession.SmokeSeconds > 0 || settings.TapBuffer, settings.SmoothMotion);
        _reader.IgnoreHeld();
        if (KunioSession.Palette is { } palette) _palette = new NesPalette(palette);
        ClassicViewRule? view = _palette == null ? null : _config.ViewRule;
        byte[] start = tap.Inner.SaveState();
        _picture = new PpuFrameSource(KunioSession.Prg, KunioSession.Chr, start.AsSpan(0, ClassicMatch.StateSize), view);
        _picture.SmoothCamera = settings.SmoothCamera;
        _picture.SmoothMotion = settings.SmoothMotion;
        _picture.Rules = MatchRules.ForNetplay(_config, client.LastStart.Squad != null);
        _picture.LoadSnapshot(start);
        if (_config.Mode == MatchMode.Minibattle && client.LastStart.Squad == null)
        {
            int reserve = (client.Match.Session.Window + RollbackSession.MaxDelay) * MatchRate.FramesPerStep(_config.SimulationFps);
            HighlightSession.Room.Start(_picture, _palette, client.LastStart.Series.Games + 1, settings.SeriesHighlights, reserve);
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
            if (KunioSession.Content?.Kits is { Count: > 0 } kits) _picture.UseKits(kits, system);
            if (KunioSession.Content?.SpriteSheets is { Count: > 0 } art) _picture.UseSheets(art, system);
            // E20.k: the match's kit picks from Start (the captains' and the server's for a side without humans), as offline (E20.h).
            Kunio.Game.Presentation.Modern.MatchKits matchKits = MatchKitChoice.NetKits(client.LastStart, _config);
            if (!MatchKitChoice.AllOriginal(matchKits)) _picture.SetMatchKits(matchKits, system);
            GD.Print($"NetMatch kits: {client.LastStart.Pick(0)} / {client.LastStart.Pick(1)}: {MatchKitChoice.Describe(matchKits, _config, KunioSession.Prg, system)}");
            if (KunioSession.SpriteImage is { } sprites)
            {
                _picture.UseT358Players(sprites, system);
                for (int side = 0; side < 2; side++) _picture.SetArtTeam(side, TeamChoice.ArtTeam(_config, _config.HostTeam ^ side));
            }
        }
        if (view != null)
        {
            _picture.Hud = ClientText.Hud(settings, _config);
            _picture.Hud.SetSeries(_config, client.LastStart.Series);
            tap.Inner.PadHumans.CopyTo(_picture.Hud.PadHumans);
            _picture.Hud.PlayerName = ActiveName;
        }
        _drawn = client.Match.Session.Present;
        tap.Take(0);
        tap.Sync(_drawn);

        _settings = settings;
        if (view == ClassicViewRule.Fill)
        {
            _frame = new FillFrame { Visible = false };
            _screen.GetParent().AddChild(_frame);
            _screen.GetParent().MoveChild(_frame, _screen.GetIndex());
            GetViewport().SizeChanged += FitField;
            FitField();
            _content = new Rect2I(0, 0, _picture.Width, _picture.Height);
            _screen.SetMeta(VideoApplier.FillMeta, _content);
        }
        Resize(_picture.Width, _picture.Height, force: true);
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
        _reader.ConfigureMatch(settings.TapBuffer, settings.SmoothMotion);
        _picture.SmoothMotion = settings.SmoothMotion;
        _picture.SmoothCamera = settings.SmoothCamera;
        if (_picture.Hud is { } hud) hud.ShowCommentator = settings.Commentator;
    }

    public override void _ExitTree()
    {
        _trace?.Report(_clock.Dropped, _picture.Queued + _picture.WaitingForDisplay);
        if (_frame != null) GetViewport().SizeChanged -= FitField;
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
        if (_client.Match is { Session.Human: > 0, Session.InHeldBreak: false })
        {
            if (_reader.TapBuffer) _reader.Buffer(0, _reader.Current(0));
        }
        else _reader.ClearTaps();
        NetSession.Tick(0, _sample);
        if (_leaving) return;
        if (_client.Match is not { } match) { OnMatchEnded(); return; }
        if (match.Session.InHeldBreak) _reader.ClearTaps();

        _trace?.Advance(Math.Max(0, match.Session.Present - _drawn), match.Session.ResimulatedSteps, match.HeldSteps);
        DrawNewSteps(match.Session);
        _picture.ConfirmGoals(match.Session.ConfirmedSteps);
        int frames = _clock.Advance(micros);
        int dropped = _picture.TrimNetworkBurst(frames, _writes);
        _trace?.NetworkQueue(_picture.Queued, frames, dropped);
        _droppedFrames += dropped;
        for (int i = 0; i < frames; i++)
        {
            if (!_picture.ConsumeFrame(_writes)) break;
            _shownFrames++;
            _audio!.PushFrame(_writes);
        }
        if (_picture.PresentFrame(ref _indices, _colours, recovering: dropped != 0))
        {
            Show();
            _trace?.Upload(_picture, _elapsedUsec);
        }
        UpdateStatus(match);
        if (NetSession.SmokeSeconds > 0)
        {
            NetSmoke.CheckPingSidebar(_pings, _shownFrames);
            EscSmoke();
        }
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
            _picture.LoadSnapshot(e.Before, e.Step);
            try
            {
                if (i < entries.Count - draw)
                {
                    _picture.StepQuietly(PadsOf(e.Inputs), preserveMusic: i >= entries.Count - due);
                    _quietSteps++;
                    continue;
                }
                _rollbackAudio.Correct(_picture, e.ApuBefore);                  // E5.n: the synth follows the corrected run
                _picture.LoadSnapshot(e.Before);
                _picture.Step(PadsOf(e.Inputs), session.Present - entries.Count + i, _elapsedUsec);
                _trace?.Queue(_picture.Queued);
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
        if (_frame != null)
        {
            var content = _picture.TakenContent;
            var rect = new Rect2I(content.X, content.Y, content.Width, content.Height);
            if (rect != _content)
            {
                _content = rect;
                _screen.SetMeta(VideoApplier.FillMeta, rect);
                Resize(content.Width, content.Height, force: false);
                VideoApplier.ApplyScreen(_settings, _screen);
            }
            _palette!.ToRgbRect(_indices, _picture.TakenWidth, content, _rgb, _picture.HasExtraColours ? _colours : null);
            _picture.PaintTakenArt(_rgb, _width, _height, content.X, content.Y);
            _frame.Visible = _picture.TakenField && _frame.UpdateArt(_picture, _colours);
        }
        else if (_palette != null)
        {
            Resize(_picture.TakenWidth, _picture.TakenHeight, force: false);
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
