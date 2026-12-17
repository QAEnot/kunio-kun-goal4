using Godot;
using Kunio.Client.Boot;
using Kunio.Client.Settings;
using Kunio.Game.Core.Flow;
using Kunio.Game.Core.Sprites;
using Kunio.Game.Presentation.Modern;

namespace Kunio.Client.Ui.Screens;

/// <summary>E20.j: shows <see cref="KitScreen"/> to the locker room's captain (<see cref="Pad"/>) with the kit of their team (config team
/// <see cref="Team"/>, the match's pick, <see cref="MatchKitChoice.Picks"/>); every change becomes the team's kit for the match and is saved
/// for the team (<see cref="MatchKitChoice.Remember"/>). Needs T358's image (its kit table); the locker room offers the item only with it.</summary>
public partial class KitView : UiScreenView
{
    public const string ScenePath = "res://Scenes/Ui/Kit.tscn";

    public static int Pad { get; internal set; }

    /// <summary>The captain's config team (0 or 1).</summary>
    public static int Team { get; internal set; }

    /// <summary>Whether a change is saved to the settings file (the smoke turns it off).</summary>
    public static bool Save { get; internal set; } = true;

    private KitScreen? _screen;

    protected override UiScreen CreateScreen(ClientSettings settings)
    {
        MatchConfig config = KunioSession.Config ?? new MatchConfig();
        T358SpriteImage? image = KunioSession.SpriteImage;
        KitPick pick = KitPick.Default(Team == config.HostTeam ? 0 : 1);
        System.Func<byte, bool>? clashes = null;
        if (image != null)
        {
            // The match's picks (team select's, else the saved or default kit and a random one for a computer side).
            if (MatchKitChoice.Picks[0]?.Team != config.Team(0) || MatchKitChoice.Picks[1]?.Team != config.Team(1))
                MatchKitChoice.PicksFor(config, image, unchecked((uint)System.Environment.TickCount));
            pick = MatchKitChoice.Picks[Team]!.Value.Pick;
            clashes = field => KitPick.Clashes(image, field, MatchKitChoice.Picks[Team ^ 1]!.Value.Pick.Field);
        }
        TeamLineup lineup = config.Lineup(Team);
        int team = Kunio.Client.Boot.TeamChoice.ImageTeam(config, Team);   // E7.u: a mod team's own art
        var screen = new KitScreen(ClientText.For(settings), Pad, pick, clashes, team, lineup.Characters[0], lineup.Characters[TeamLineup.Goalkeeper]);
        screen.Changed += kit =>
        {
            MatchKitChoice.Picks[Team] = (config.Team(Team), kit);           // E25.ab: by the config team (a mod team's art id differs)
            if (MatchKitChoice.Avoid(config, Team, unchecked((uint)System.Environment.TickCount)))   // E20.g: a computer side moves aside
                GD.Print($"Kit: the computer side takes {MatchKitChoice.Picks[Team ^ 1]!.Value.Pick}");
            GD.Print($"Kit: config team {Team} (team {team}) wears {kit}{(screen.Clash ? ", clashes" : "")}");
            if (Save) MatchKitChoice.Remember(team, kit);
        };
        screen.Closed += () => { if (ReadPads) GetTree().ChangeSceneToFile(LockerRoomView.ScenePath); };
        _screen = screen;
        return screen;
    }

    protected override void Recolour(byte[] extra)
    {
        if (_screen == null || KunioSession.SpriteImage is not { } image) return;
        for (int item = 0; item < KitScreen.BackItem; item++)
        {
            (int part, int index) = KitScreen.ColourOf(_screen.Pick, item);
            Put(extra, KitScreen.Swatch(item), KitPick.Colour(image, part, index));
        }
    }

    private static void Put(byte[] extra, byte index, (byte R, byte G, byte B) c)
    {
        int at = (index - 64) * 3;
        extra[at] = c.R;
        extra[at + 1] = c.G;
        extra[at + 2] = c.B;
    }
}
