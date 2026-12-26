using Godot;
using Kunio.Client.Boot;
using Kunio.Client.Settings;
using Kunio.Game.Core.Flow;

namespace Kunio.Client.Ui.Screens;

/// <summary>Shows <see cref="TacticsScreen"/> (E14.h.2) for the locker room's team (<see cref="Team"/>, config team 0/1) to its captain
/// (<see cref="Pad"/>); the result goes into the session's config (the match is started from it after the locker room) and the locker
/// room comes back.</summary>
public partial class TacticsView : UiScreenView
{
    public const string ScenePath = "res://Scenes/Ui/Tactics.tscn";

    public static int Team { get; internal set; }

    /// <summary>E14.r: the tactics byte (<c>$05D3</c>) of config teams 0 and 1 as their captains set it ("План на игру").</summary>
    public static byte[] Plans { get; } = { TacticsScreen.DefaultPlan, TacticsScreen.DefaultPlan };
    public static int Pad { get; internal set; }

    protected override byte Tune => 0;                                          // E14.o: the locker room's tune goes on

    protected override UiScreen CreateScreen(ClientSettings settings)
    {
        MatchConfig config = KunioSession.Config ?? new MatchConfig();
        int team = config.Team(Team);
        var screen = new TacticsScreen(ClientText.For(settings), team, config.Lineup(Team),
            c => KunioSession.Prg is { } prg ? PlayerCards.Read(prg, team, c) : default, Pad, Plans[Team])
        { FaceTeam = Kunio.Client.Boot.TeamChoice.ArtTeam(config, Team), MatchTeam = Team };   // E7.u
        screen.Done += (lineup, plan) =>
        {
            if (!ReadPads) return;                                              // the smoke test checks the line-up itself
            Plans[Team] = plan;
            KunioSession.Config = Team == 0 ? MatchConfigs.With(config, lineup0: lineup) : MatchConfigs.With(config, lineup1: lineup);
            GD.Print($"Tactics: team {Team + 1} formation {lineup.Formation}, characters {string.Join(",", lineup.Characters.ToArray())}, plan ${plan:X2}");
            GetTree().ChangeSceneToFile(LockerRoomView.ScenePath);
        };
        return screen;
    }
}
