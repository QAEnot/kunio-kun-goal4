using Kunio.Game.Core;
using System.Collections.Generic;
using Godot;
using Kunio.Client.Boot;
using Kunio.Client.Input;
using Kunio.Client.Settings;
using Kunio.Game.Content.Text;
using Kunio.Game.Core.Flow;

namespace Kunio.Client.Ui.Screens;

/// <summary>
/// Shows <see cref="LockerRoomScreen"/> (E14.h.1) to each human team's captain in turn, as T358 passes its 02/84 menu from team 0 to team 1
/// (<c>$05CC</c>): the left (host) team's captain first, then the right team's; a computer team is skipped. When the last one
/// chooses В игру the match scene opens (it then starts the match: the versus screen is over).
/// </summary>
public partial class LockerRoomView : UiScreenView
{
    public const string ScenePath = "res://Scenes/Ui/LockerRoom.tscn";

    /// <summary>The half the locker room is before (1-4).</summary>
    public static int Half { get; internal set; } = 1;

    private static byte _music;

    /// <summary>E14.h.5: the match's tune chosen in the locker room (<c>$055A</c>, as 02/0B writes it), 0: the default. One for the match:
    /// a later choice replaces it (T358 keeps one byte too).</summary>
    public static byte Music
    {
        get => _music;
        internal set { _music = value; Track = ""; }
    }
    internal static string Track { get; set; } = "";
    internal static string TrackForMatch()
    {
        if (Music != 0 || KunioSession.Career != null) return Track;
        if (KunioSession.Config is { } config)
        {
            string? id = TeamChoice.Id(config, config.HostTeam);
            if (id == null && KunioSession.Content?.Teams is { } registry)
                id = registry.Entries[config.Team(config.HostTeam)].StableId;
            if (id != null && Audio.Soundtrack.Assigned("team/" + id) is { Length: > 0 } own) return own;
        }
        if (StadiumChoice.Selected?.Music is { Length: > 0 } key && Audio.Soundtrack.Library.Tracks.ContainsKey(key)) return key;
        return Audio.Soundtrack.Assigned("match");
    }

    protected override string MusicKey => Audio.Soundtrack.Assigned(Half > 1 ? "break" : "locker");

    /// <summary>Index into <see cref="Captains"/> of the captain at the menu.</summary>
    public static int Turn { get; internal set; }

    /// <summary>The left captain goes first. Minibattle pads follow human numbers, independent of the field side.</summary>
    public static IReadOnlyList<(int Team, int Pad)> Captains(MatchConfig config)
    {
        var list = new List<(int, int)>();
        for (int side = 0; side < 2; side++)
        {
            int team = side ^ config.HostTeam;
            if (config.Humans(team) == 0) continue;
            list.Add((team, config.Mode == MatchMode.Minibattle ? LocalHumans.CaptainPad(config, team) : side));
        }
        return list;
    }

    private LockerRoomScreen? _screen;
    private double _time;

    /// <summary>E18.j: the figures' animation runs at the NES's 60 frames a second.</summary>
    public override void _Process(double delta)
    {
        _time += delta;
        if (_screen != null) _screen.Frame = 1 + (long)(_time * 60);
        base._Process(delta);
    }

    protected override UiScreen CreateScreen(ClientSettings settings)
    {
        MatchConfig config = KunioSession.Config ?? new MatchConfig();
        IReadOnlyList<(int Team, int Pad)> captains = Captains(config);
        (int team, int pad) = Turn < captains.Count ? captains[Turn] : (config.HostTeam, 0);
        Strings text = ClientText.For(settings);
        TeamLineup lineup = config.Lineup(team);                   // E18.j: the hack's $0532 of objects 0/1 and 10/11
        var figures = new LockerFigures(Kunio.Client.Boot.TeamChoice.ImageTeam(config, team), Kit(config, team), lineup.Characters[0], lineup.Characters[TeamLineup.Goalkeeper]);
        var screen = new LockerRoomScreen(text, Half, pad, figures);
        _screen = screen;
        screen.Enabled.Add(LockerRoomScreen.Item.Tactics);                     // E14.h.2
        screen.Enabled.Add(LockerRoomScreen.Item.Music);                       // E14.h.5
        screen.Enabled.Add(LockerRoomScreen.Item.Weather);                     // E14.h.4
        screen.Enabled.Add(LockerRoomScreen.Item.Info);                        // E18.k
        if (Half == 1 && KunioSession.SpriteImage != null) screen.Enabled.Add(LockerRoomScreen.Item.Kit);   // E20.d/E20.j: one kit for the match, from T358's table
        if (Half == 1) screen.PlayBlocked = () => MatchKitChoice.Clash(config);  // E20.g: no start in clashing kits
        screen.PlayRefused += () => GD.Print($"Locker room: kits clash ({MatchKitChoice.Picks[0]?.Pick} / {MatchKitChoice.Picks[1]?.Pick}), В игру refused");
        screen.Chosen += item =>
        {
            if (item == LockerRoomScreen.Item.Tactics)
            {
                TacticsView.Team = team;
                TacticsView.Pad = pad;
                if (ReadPads) GetTree().ChangeSceneToFile(TacticsView.ScenePath);
                return;
            }
            if (item == LockerRoomScreen.Item.Music)
            {
                MusicView.Pad = pad;
                if (ReadPads) GetTree().ChangeSceneToFile(MusicView.ScenePath);
                return;
            }
            if (item == LockerRoomScreen.Item.Weather)
            {
                ForecastView.Pad = pad;
                if (ReadPads) GetTree().ChangeSceneToFile(ForecastView.ScenePath);
                return;
            }
            if (item == LockerRoomScreen.Item.Kit)
            {
                KitView.Team = team;
                KitView.Pad = pad;
                if (ReadPads) GetTree().ChangeSceneToFile(KitView.ScenePath);
                return;
            }
            if (item == LockerRoomScreen.Item.Info)
            {
                InformationView.Pad = pad;
                if (ReadPads) GetTree().ChangeSceneToFile(InformationView.ScenePath);
                return;
            }
            if (item != LockerRoomScreen.Item.Play) return;
            Turn++;
            if (!ReadPads) return;
            if (Turn < captains.Count) GetTree().ChangeSceneToFile(ScenePath);
            else
            {
                Turn = 0;
                GD.Print($"Locker room: both captains ready (half {Half}, held match {(KunioSession.HeldMatch is { } h ? $"yes, $0559 = {h.ReadState().HalfIndex}, steps {h.Steps}" : "no: the match starts again")})");
                if (KunioSession.HeldMatch is { } held) EndBreak(held, config);
                else Restart();
                GetTree().ChangeSceneToFile(WeatherView.MatchScene);
            }
        };
        return screen;
    }

    /// <summary>E14.n: at half time the human teams' line-ups of the config go into the held match (02/07's bytes), and its break ends.</summary>
    public static void EndBreak(Kunio.Client.Video.PpuFrameSource held, MatchConfig config)
    {
        held.EndBreak(ram =>
        {
            if (Music != 0) new ClassicMatchEditor(ram).SetFieldTune(Music);                                 // E14.h.5: the second half's kickoff plays it
            foreach (var (team, _) in Captains(config))
            {
                int side = team ^ config.HostTeam;
                new ClassicTeamEditor(ram, side).SetTactics(TacticsView.Plans[team]);
                MatchRules.WriteLineup(ram, side, config.Lineup(team), Teams.FirstCharacter(config.Team(team)));
            }
            for (int t = 0; t < 2; t++)
                if (config.Humans(t) == 0)
                    MatchRules.WriteLineup(ram, t ^ config.HostTeam, config.Lineup(t), Teams.FirstCharacter(config.Team(t)));
        });
    }

    // The match starts from the config as the locker room left it (E14.h.2: formation and characters): MatchStarter again.
    private static void Restart()
    {
        if (KunioSession.Config is not { } config) return;
        MatchStart? start = WeatherView.TryStart(config, out string? error);
        if (start == null) { GD.PrintErr($"Locker room: the match cannot start with these line-ups: {error}"); return; }
        WeatherView.Use(config, start);
        if (Music != 0) new ClassicMatchEditor(KunioSession.StartState!).SetFieldTune(Music);               // E14.h.5: the kickoff requests $055A
        foreach (var (team, _) in Captains(config))
            new ClassicTeamEditor(KunioSession.StartState!, team ^ config.HostTeam).SetTactics(TacticsView.Plans[team]);
        KunioSession.VersusState = null;                                        // the versus screen was shown already
    }

    // E25.ab: config team `team`'s match pick (team select's or the Kit menu's, filled as KitView does), the side's default without
    // T358's image.
    private static Kunio.Game.Presentation.Modern.KitPick Kit(MatchConfig config, int team)
    {
        if (KunioSession.SpriteImage is not { } image) return Kunio.Game.Presentation.Modern.KitPick.Default(team == config.HostTeam ? 0 : 1);
        if (MatchKitChoice.Picks[0]?.Team != config.Team(0) || MatchKitChoice.Picks[1]?.Team != config.Team(1))
            MatchKitChoice.PicksFor(config, image, unchecked((uint)System.Environment.TickCount));
        return MatchKitChoice.Picks[team]!.Value.Pick;
    }
}
