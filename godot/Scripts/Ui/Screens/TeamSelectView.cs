using System;
using Godot;
using System.Linq;
using Kunio.Game.Content.Statistics;
using Kunio.Client.Boot;
using Kunio.Client.Settings;
using Kunio.Game.Core.Flow;
using Kunio.Game.Presentation.Modern;

namespace Kunio.Client.Ui.Screens;

/// <summary>Shows <see cref="TeamSelectScreen"/> (E14.c) for the config of the main menu and the series of this run (<see cref="Series"/>).
/// Done keeps the config in <see cref="NextMatch"/> (the match start from it is E14.g) and returns to the boot screen; back goes to the menu.</summary>
public partial class TeamSelectView : UiScreenView
{
    protected override string MusicKey => Audio.Soundtrack.Assigned("teams");
    public const string ScenePath = "res://Scenes/Ui/TeamSelect.tscn";

    /// <summary>The minibattle series of this run (wins, used and banned teams, picks).</summary>
    public static Series? Series { get; set; }

    /// <summary>The config of the next match: menu settings and both teams.</summary>
    public static MatchConfig? NextMatch { get; internal set; }

    // A retry is tied to one unfinished fixture. Returning from a settings screen
    // must not reopen the initial ban draw, even when the draw banned zero teams.
    internal static (Series Series, int Games)? Retry;
    internal static bool Reselecting => Retry is { } retry && retry.Series == Series && retry.Games == Series.Games;

    internal static void RetryGame(MatchConfig config)
    {
        if (Series == null) throw new InvalidOperationException("No series in progress");
        Retry = (Series, Series.Games);
        Series.ClearPick(0);
        Series.ClearPick(1);
        MainMenuView.Chosen = config;
        NextMatch = MatchSettingsView.NextMatch = null;
    }

    internal static MatchConfig ForNextGame()
    {
        MatchConfig config = MainMenuView.Chosen ?? new MatchConfig(allowSameTeam: true);
        if (config.Mode == MatchMode.Minibattle)
        {
            int host = Kunio.Game.Core.Flow.Series.HostForNextGame(Series?.Games ?? 0, MainMenuView.HostInterval);
            if (host != config.HostTeam) config = MatchConfigs.With(config, hostTeam: host);
        }
        if (config.CpuDuel && NextMatch is { CpuDuel: true } previous)
            config = MatchConfigs.With(config, botSpeed: previous.BotSpeed, botSpeed1: previous.BotSpeed1);
        return config;
    }

    protected override UiScreen CreateScreen(ClientSettings settings)
    {
        var config = ForNextGame();
        Series ??= new Series(unchecked((uint)System.Environment.TickCount64) | 1, config.AllowSameTeam);
        var screen = new TeamSelectScreen(ClientText.For(settings), config, Series, Kits(settings), Rows(settings),
            new[] { TeamChoice.Id(config, 0), TeamChoice.Id(config, 1) }, Reselecting);
        if (config.Mode == MatchMode.Minibattle)
        {
            var last = Series.Games == 0 ? null : ResultsView.Recording;
            screen.Summary = new MinibattleSummary(Series.Games, last?.Series, last?.Match,
                last is { } id ? StatisticsView.Archive(id.Series).Select(e => e.Report) : []);
        }
        screen.KitChosen += (side, team, pick) =>
        {
            GD.Print($"Team select: side {side} team {team} kit {pick}");
            if (!ReadPads) return;                                              // the smoke tests do not write the settings
            settings.Kits[team] = pick.ToString();
            MatchKitChoice.Remember(team, pick);
        };
        screen.Done += c =>
        {
            NextMatch = c;
            if (ReadPads) StadiumChoice.Reset();
            TeamChoice.Set(c, screen.PickedId(0), screen.PickedId(1));        // E7.o
            if (screen.Kits != null)
            {
                // E20.i: the match wears the kits of this screen (config team = side).
                MatchKitChoice.ClearPicks();
                for (int side = 0; side < 2; side++) MatchKitChoice.Picks[side] = (c.Team(side), screen.KitOf(side));
            }
            if (!ReadPads) return;
            GD.Print($"Team select: {c.Team(0)} vs {c.Team(1)}, autoban {c.AutobanCount}");
            GetTree().ChangeSceneToFile(MatchSettingsView.ScenePath);
        };
        screen.GoBack += () => { if (ReadPads) GetTree().ChangeSceneToFile(MainMenuView.ScenePath); };
        return screen;
    }

    /// <summary>E7.o: the registry's teams without the hidden ones (docs/CONTENT_PACKS.md §3.19); null without a pack: the classic list.</summary>
    public static System.Collections.Generic.List<TeamSelectScreen.TeamRow>? Rows(ClientSettings settings)
    {
        if (KunioSession.Content is not { } content) return null;
        var hidden = new System.Collections.Generic.HashSet<string>(settings.HiddenTeams);
        var text = ClientText.For(settings);
        var rows = new System.Collections.Generic.List<TeamSelectScreen.TeamRow>();
        // The classic teams in T358's order, then the mod teams in registry order.
        foreach (int t in TeamSelectScreen.Order)
            if (!hidden.Contains(content.Teams.ClassicId(t))) rows.Add(new TeamSelectScreen.TeamRow(t));
        foreach (var e in content.Teams.ModTeams)
            if (!hidden.Contains(e.StableId))
                rows.Add(new TeamSelectScreen.TeamRow(e.ClassicIndex, e.StableId, e.Name(text), Art: KunioSession.ArtTeam(e)));
        return rows;
    }

    /// <summary>E20.i: the kit rules of the screen from T358's image (null without it: no kit stages). A human side starts from the team's
    /// saved kit, else the side's default; a computer side takes a random kit that does not clash.</summary>
    public static TeamSelectScreen.TeamKits? Kits(ClientSettings settings)
    {
        if (KunioSession.SpriteImage is not { } image) return null;
        uint seed = unchecked((uint)System.Environment.TickCount);
        return new TeamSelectScreen.TeamKits(
            (side, team) => Kept(side) ?? ((uint)team < (uint)settings.Kits.Length && KitPick.TryParse(settings.Kits[team], out KitPick saved) ? saved : KitPick.Default(side)),
            (side, team, other) => Kept(side) is { } kept && !KitPick.Clashes(image, kept, other) ? kept
                : KitPick.RandomAgainst(image, other, seed += 0x9E3779B9u),
            (a, b) => KitPick.Clashes(image, a, b));
    }

    /// <summary>E25.d (developer 2026-12-15): after a match of the series a side keeps the kit it wore (the match's picks by config
    /// team = side), whatever team it picks next; null before the first match.</summary>
    private static KitPick? Kept(int side) => Series is { Games: > 0 } && MatchKitChoice.Picks[side] is { } kept ? kept.Pick : null;
}

/// <summary>Saves and restores the menu flow's static state (the smoke tests must not leave a series or config behind).</summary>
public sealed class MenuState : IDisposable
{
    private readonly int _target = MainMenuView.WinTarget;
    private readonly int _interval = MainMenuView.HostInterval;
    private readonly MatchConfig? _chosen = MainMenuView.Chosen;
    private readonly Series? _series = TeamSelectView.Series;
    private readonly (Series, int)? _retry = TeamSelectView.Retry;
    private readonly MatchConfig? _teams = TeamSelectView.NextMatch, _settings = MatchSettingsView.NextMatch;

    public void Dispose()
    {
        MainMenuView.WinTarget = _target;
        MainMenuView.HostInterval = _interval;
        MainMenuView.Chosen = _chosen;
        TeamSelectView.Series = _series;
        TeamSelectView.Retry = _retry;
        TeamSelectView.NextMatch = _teams;
        MatchSettingsView.NextMatch = _settings;
    }
}
