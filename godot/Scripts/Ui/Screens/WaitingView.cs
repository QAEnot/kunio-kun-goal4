using Kunio.Client.Boot;
using Kunio.Client.Settings;
using Kunio.Game.Core.Flow;
using Kunio.Game.Presentation.Modern;

namespace Kunio.Client.Ui.Screens;

/// <summary>
/// E30.e: shows <see cref="WaitingScreen"/>, created from code (as the lobby's views are): set <see cref="Left"/>, <see cref="Right"/> (or
/// <see cref="Config"/>), <see cref="Message"/> before it enters the tree, <see cref="Progress"/> any time. The figures and the ball run at
/// the NES's 60 frames a second; the pads are not read (nothing to choose).
/// </summary>
public partial class WaitingView : UiScreenView
{
    private WaitingScreen? _screen;
    private double _time;
    private (long Done, long Total)? _progress;

    public WaitingView() => ReadPads = false;

    /// <summary>The left side's figures (null: from <see cref="Config"/>'s host team).</summary>
    public LockerFigures? Left { get; set; }

    /// <summary>The right side's, drawn mirrored (null: from <see cref="Config"/>'s other team, else the left side's).</summary>
    public LockerFigures? Right { get; set; }

    /// <summary>The match whose teams stand left and right (the default kits; null: <see cref="KunioSession.Config"/>).</summary>
    public MatchConfig? Config { get; set; }

    private bool _exact;

    /// <summary>E30.u: exactly these figures, settable any time: a null side has none (not <see cref="Config"/>'s).</summary>
    public void SetFigures(LockerFigures? left, LockerFigures? right)
    {
        _exact = true;
        Left = left;
        Right = right;
        if (_screen == null) return;
        _screen.Left = left;
        _screen.Right = right;
    }

    private string? _message;
    private WaitingInfo? _info;

    /// <summary>Another message (null: the locker room's); settable any time (E30.j).</summary>
    public string? Message
    {
        get => _message;
        set { _message = value; if (_screen != null) _screen.Message = value; }
    }

    /// <summary>E30.j: the room's information around the figures (an info spectator), settable any time; null: none.</summary>
    public WaitingInfo? Info
    {
        get => _info;
        set { _info = value; if (_screen != null) _screen.Info = value; }
    }

    /// <summary>A download in progress (bytes done, in all); null: no progress line.</summary>
    public (long Done, long Total)? Progress
    {
        get => _progress;
        set { _progress = value; if (_screen != null) _screen.Progress = value; }
    }

    public WaitingScreen? Waiting => _screen;

    /// <summary>The coach (position 0) and captain (the goalkeeper) of config team <paramref name="team"/> in <paramref name="kit"/>, as the
    /// locker room shows them (E18.j).</summary>
    public static LockerFigures Figures(MatchConfig config, int team, KitPick kit)
    {
        TeamLineup lineup = config.Lineup(team);
        return new LockerFigures(TeamChoice.ImageTeam(config, team), kit, lineup.Characters[0], lineup.Characters[TeamLineup.Goalkeeper]);
    }

    public override void _Process(double delta)
    {
        _time += delta;
        if (_screen != null) _screen.Frame = 1 + (long)(_time * 60);
        base._Process(delta);
    }

    protected override UiScreen CreateScreen(ClientSettings settings)
    {
        LockerFigures? left = Left, right = Right;
        if (!_exact)
        {
            if ((left == null || right == null) && (Config ?? KunioSession.Config) is { } config)
            {
                int host = config.HostTeam;
                left ??= Figures(config, host, KitPick.Default(0));
                right ??= Figures(config, host ^ 1, KitPick.Default(1));
            }
            right ??= left;
        }
        WaitingBall? ball = null;
        if (KunioSession.Prg is { } rom && KunioSession.Chr is { } chr)
        {
            try { ball = new WaitingBall(rom, chr); }
            catch (System.NotSupportedException e) { Godot.GD.PrintErr($"Waiting screen: no ball ({e.Message})"); }
        }
        _screen = new WaitingScreen(ClientText.For(settings), left, right, KunioSession.SpriteImage, ball) { Message = _message, Progress = _progress, Info = _info };
        return _screen;
    }
}
