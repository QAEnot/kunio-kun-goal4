using System.Collections.Generic;
using Godot;
using Kunio.Client.Boot;
using Kunio.Client.Settings;
using Kunio.Game.Core.Flow;
using Kunio.Game.Presentation.Modern;

namespace Kunio.Client.Ui.Screens;

/// <summary>E20.d: shows <see cref="KitScreen"/> to the locker room's captain (<see cref="Pad"/>) with the kits of their team (config team
/// <see cref="Team"/>); the choice becomes the team's kit for the match (<see cref="MatchKitChoice.Names"/>).</summary>
public partial class KitView : UiScreenView
{
    public const string ScenePath = "res://Scenes/Ui/Kit.tscn";

    public static int Pad { get; internal set; }

    /// <summary>The captain's config team (0 or 1).</summary>
    public static int Team { get; internal set; }

    private KitScreen? _screen;

    protected override UiScreen CreateScreen(ClientSettings settings)
    {
        MatchConfig config = KunioSession.Config ?? new MatchConfig();
        IReadOnlyList<KitRow> rows = Rows(config.Team(Team));
        int current = 0;
        for (int i = 0; i < rows.Count; i++) if (rows[i].Name == MatchKitChoice.Names[Team]) current = i;
        var screen = new KitScreen(ClientText.For(settings), Pad, rows, current);
        screen.Chosen += row =>
        {
            MatchKitChoice.Names[Team] = screen.Rows[row].Name;
            GD.Print($"Kit: config team {Team} chose '{screen.Rows[row].Name}'");
            if (ReadPads) GetTree().ChangeSceneToFile(LockerRoomView.ScenePath);
        };
        screen.Closed += () => { if (ReadPads) GetTree().ChangeSceneToFile(LockerRoomView.ScenePath); };
        _screen = screen;
        return screen;
    }

    /// <summary>The kits team <paramref name="team"/> (0-13) offers, with their swatch colours (at most <see cref="KitScreen.MaxRows"/>).</summary>
    public static IReadOnlyList<KitRow> Rows(int team)
    {
        var rows = new List<KitRow>();
        byte[]? palette = KunioSession.Palette;
        foreach (string name in MatchKitChoice.KitNames(KunioSession.Content, team))
        {
            if (rows.Count == KitScreen.MaxRows) break;
            Kit kit = MatchKitChoice.KitOf(KunioSession.Content, team, false, name);
            (byte, byte, byte) shirt = (255, 255, 255), shorts = shirt;
            if (palette != null && KunioSession.Prg is { } rom)
            {
                shirt = MatchKitChoice.Rgb(kit, KitRole.Shirt, team, rom, palette);
                shorts = MatchKitChoice.Rgb(kit, KitRole.Shorts, team, rom, palette);
            }
            rows.Add(new KitRow(name, shirt, shorts));
        }
        return rows;
    }

    protected override void Recolour(byte[] extra)
    {
        if (_screen == null) return;
        for (int row = 0; row < _screen.Rows.Count; row++)
        {
            Put(extra, KitScreen.Swatch(row, 0), _screen.Rows[row].Shirt);
            Put(extra, KitScreen.Swatch(row, 1), _screen.Rows[row].Shorts);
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
