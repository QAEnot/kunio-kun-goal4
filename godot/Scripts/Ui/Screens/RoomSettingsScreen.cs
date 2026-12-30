using System;
using System.Linq;
using Kunio.Client.Input;
using Kunio.Client.Settings;
using Kunio.Game.Content.Text;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;

namespace Kunio.Client.Ui.Screens;

/// <summary>
/// E5.s: the netplay room's match settings, two tabs in the game's UI kit: the mode (as the main menu: Minibattle with +penalties and
/// +overtime, PK tournament, PK training), the half time (1-10 min), bot speed, humidity, the view rule (16:9 / 4:3 / fill), the super shots
/// (original / hack) and the skills (original / hack, E32.f). The owner or the home captain edits it (Start or A on the last row: <see cref="Started"/> with <see cref="ToConfig"/>; B on the first row
/// leaves); for the others it is <see cref="ReadOnly"/>: the room's settings, any of A/B/Start leaves. Every other field of the config
/// (humans, teams, line-ups...) is kept from the one given.
/// </summary>
public sealed class RoomSettingsScreen : UiScreen
{
    public const int ValuesX = 104, LabelX = 16;
    public static readonly ClassicViewRule[] Views = { ClassicViewRule.Wide, ClassicViewRule.Classic, ClassicViewRule.Fill };

    private MatchConfig _base;
    private readonly int _lead;
    private readonly bool _hasGames, _career, _conditions;
    public int HostInterval { get; private set; }
    private bool _extras;
    private int _rain, _wind, _surface, _lightning, _tornado, _bans, _host;
    private bool _select;
    public int WinTarget { get; private set; }
    private UiValueRow _target = null!;

    public RoomSettingsScreen(Strings text, MatchConfig config, bool readOnly = false, int lead = 0, bool hasGames = false, bool career = false,
        int hostInterval = Series.DefaultHostInterval, bool conditions = false) : base(text)
    {
        ReadOnly = readOnly;
        _lead = lead;
        _hasGames = hasGames || lead > 0;
        _career = career;
        HostInterval = hostInterval;
        _conditions = conditions;
        _base = config ?? throw new ArgumentNullException(nameof(config));
        Take(config);
        Init();
    }

    public bool ReadOnly { get; }
    public int Mode { get; private set; }
    public bool Penalties { get; private set; }
    public bool Overtime { get; private set; }
    public int Minutes { get; private set; }
    public int BotSpeed { get; private set; }
    public int Humidity { get; private set; }
    public int View { get; private set; }
    public int Shots { get; private set; }
    public int Skills { get; private set; }
    public bool GoalReplays { get; private set; }
    public int ReplaySeconds { get; private set; }
    public int ReplaySlowdown { get; private set; }
    public int SimulationFps { get; private set; }

    public UiOptionGrid ModeGrid { get; private set; } = null!;
    public UiValueRow HalfRow { get; private set; } = null!;
    public UiOptionRow ViewRow { get; private set; } = null!;
    public UiOptionRow RateRow { get; private set; } = null!;

    /// <summary>The settings shown (a read-only screen follows the room's config; nothing happens when they are the same).</summary>
    public void Show(MatchConfig config, int hostInterval = Series.DefaultHostInterval)
    {
        if (config is null) throw new ArgumentNullException(nameof(config));
        if (ReferenceEquals(config, _base) && hostInterval == HostInterval) return;
        HostInterval = hostInterval;
        _base = config;
        Take(config);
        Relabel(Text);
    }

    private void Take(MatchConfig c)
    {
        Mode = (int)c.Mode;
        WinTarget = c.WinTarget;
        (_rain, _wind, _surface, _lightning, _tornado) = (c.Rain, c.Wind, (int)c.Surface, c.Lightning, c.Tornado);
        (_bans, _host, _select) = (c.AutobanCount, c.HostTeam, c.SelectSwitch);
        Penalties = c.Penalties;
        Overtime = c.Overtime;
        Minutes = Math.Clamp(c.HalfSeconds / 60, MatchSettingsScreen.MinMinutes, MatchSettingsScreen.MaxMinutes);
        BotSpeed = BotLevelMenu.Index(c.BotSpeed);
        Humidity = Math.Clamp(c.Humidity / 20, 0, 5);
        View = Math.Max(0, Array.IndexOf(Views, c.ViewRule));
        Shots = Array.IndexOf(SettingsMenuScreen.ShotRules, c.ShotRule);
        SimulationFps = c.SimulationFps;
        GoalReplays = c.GoalReplays;
        ReplaySeconds = c.ReplaySeconds;
        ReplaySlowdown = c.ReplaySlowdown;
        Skills = Array.IndexOf(SettingsMenuScreen.SkillRules, c.SkillRule);
    }

    protected override void Build()
    {
        Strings t = Text;
        Elements.Add(new UiHeader(_conditions ? t.Format("menu.left_team", _base.HostTeam + 1) : t["net.settings.title"]) { Y = 8 });
        var tabs = new UiOptionRow([t["ui.rules"], t["ui.conditions"]], _extras ? 1 : 0) { Y = 24 };
        tabs.Changed += i => { _extras = i == 1; Relabel(Text); };
        Elements.Add(tabs);
        Elements.Add(new UiLabel(t[ReadOnly ? "net.settings.host_only" : "net.settings.hint"], UiColors.Tab) { Y = 208 });
        if (_extras)
        {
            BuildConditions(t);
            return;
        }

        Elements.Add(new UiLabel(t["menu.mode"], UiColors.Other) { Y = 40, X = LabelX });
        ModeGrid = new UiOptionGrid(new[] { (t["menu.minibattle"], 24, 56), (t["menu.pk_tournament"], 136, 56), (t["menu.pk_training"], 136, 64) },
            Mode) { Y = 56 };
        ModeGrid.Changed += v => { Mode = v; EnableToggles(); };
        if (_career || _conditions) Elements.Add(new Frozen(ModeGrid));
        else Add(ModeGrid);
        _penalties = new UiToggle(t["menu.penalties"], Penalties, 32) { Y = 64 };
        _penalties.Changed += v => Penalties = v;
        Add(_penalties);
        _overtime = new UiToggle(t["menu.overtime"], Overtime, 32) { Y = 72 };
        _overtime.Changed += v => Overtime = v;
        Add(_overtime);
        int first = Math.Min(_lead + 1, Series.MaxWins);
        _target = new UiValueRow(t["menu.win_target"], Enumerable.Range(first, Series.MaxWins - first + 1).Select(n => n.ToString()), WinTarget - first)
            { Y = 87, ValueX = 184 };
        _target.Changed += i => WinTarget = first + i;
        Add(_target);
        EnableToggles();

        int min = MatchSettingsScreen.MinMinutes, max = MatchSettingsScreen.MaxMinutes;
        HalfRow = new UiValueRow(t["net.settings.half"], Enumerable.Range(min, max - min + 1).Select(m => m.ToString()), Minutes - min)
            { Y = 102, ValueX = 184 };
        HalfRow.Changed += v => Minutes = v + min;
        Add(HalfRow);
        var speed = new UiValueRow(t["net.settings.bots"], BotLevelMenu.Names(t), BotSpeed)
            { Y = 117, ValueX = 152 };
        speed.Changed += v => BotSpeed = v;
        Add(speed);
        Row(132, t["net.settings.humidity"], Enumerable.Range(0, 6).Select(i => (i * 20).ToString()), Humidity, v => Humidity = v);
        ViewRow = Row(147, t["net.settings.view"], new[] { t["net.settings.view.wide"], t["net.settings.view.classic"], t["settings.screen.fill"] }, View, v => View = v);
        Row(162, t["net.settings.shots"], new[] { t["settings.shots.hack"], t["settings.shots.original"] }, Shots, v => Shots = v);
        Row(177, t["net.settings.skills"], new[] { t["settings.shots.hack"], t["settings.shots.original"] }, Skills, v => Skills = v);

        var choices = SettingsMenuScreen.SpeedChoices(t, SimulationFps);
        RateRow = Row(192, t["settings.simulation_fps"], choices.Labels, choices.Selected, i =>
        {
            SimulationFps = ClientSettings.PlayerRates[i];
            if (choices.Selected == ClientSettings.PlayerRates.Length) Relabel(Text);
        });
        RateRow.X = 136;
    }

    private void BuildConditions(Strings t)
    {
        UiValueRow Choice(int y, string label, string[] values, int index, Action<int> set, bool enabled = true)
        {
            var row = new UiValueRow(t[label], values, index) { Y = y, ValueX = 152, Enabled = enabled };
            row.Changed += set;
            Add(row);
            return row;
        }
        string[] levels = [t["weather.off"], t["weather.light"], t["weather.medium"], t["weather.strong"]];
        string[] frequency = [t["weather.off"], t["weather.rare"], t["weather.medium"], t["weather.often"]];
        Choice(44, "weather.rain", [.. levels, t["weather.downpour"]], _rain, v => _rain = v);
        Choice(58, "weather.wind", [.. levels, t["weather.storm"]], _wind, v => _wind = v);
        Choice(72, "weather.surface", [t["weather.grass"], t["weather.ground"], t["weather.sand"]], _surface, v => _surface = v);
        Choice(86, "weather.lightning", frequency, _lightning, v => _lightning = v);
        Choice(100, "weather.tornado", frequency, _tornado, v => _tornado = v);
        Choice(118, "teams.autoban", Enumerable.Range(0, MatchConfig.MaxAutoban + 1).Select(i => i.ToString()).ToArray(),
            _bans, v => _bans = v, !_career && !_conditions && !_hasGames && Mode == (int)MatchMode.Minibattle);
        if (Mode == (int)MatchMode.Minibattle)
        {
            string[] intervals = [t["menu.host_off"], t["menu.host_single"],
                .. Enumerable.Range(2, Series.MaxHostInterval - 1).Select(n => t.Format("menu.host_interval", n))];
            Choice(132, "menu.auto_host", intervals, HostInterval, v => HostInterval = v, !_career && !_conditions && !_hasGames);
        }
        else Choice(132, "menu.host", ["1P", "2P"], _host, v => _host = v, !_career);
        Choice(146, "ui.switch", [t["menu.no"], t["menu.yes"]], _select ? 1 : 0, v => _select = v == 1, !_career);
        var toggle = Choice(166, "settings.goal_replays", [t["menu.no"], t["menu.yes"]], GoalReplays ? 1 : 0, v => GoalReplays = v == 1);
        var seconds = Choice(181, "settings.replay_seconds", SettingsMenuScreen.ReplayTimes(t),
            Array.IndexOf(SettingsMenuScreen.ReplayWindows, ReplaySeconds), v => ReplaySeconds = SettingsMenuScreen.ReplayWindows[v], GoalReplays);
        var slowdown = Choice(196, "settings.replay_slowdown", SettingsMenuScreen.ReplaySpeeds,
            ReplaySlowdown - GoalReplay.MinSlowdown, v => ReplaySlowdown = v + GoalReplay.MinSlowdown, GoalReplays);
        toggle.ValueX = seconds.ValueX = slowdown.ValueX = 132;
        toggle.Changed += _ => seconds.Enabled = slowdown.Enabled = GoalReplays;
    }

    private UiToggle _penalties = null!, _overtime = null!;

    private UiOptionRow Row(int y, string label, System.Collections.Generic.IEnumerable<string> values, int selected, Action<int> changed)
    {
        Elements.Add(new UiLabel(label, UiColors.Other) { Y = y, X = LabelX });
        var row = new UiOptionRow(values, selected) { Y = y, X = ValuesX };
        row.Changed += changed;
        Add(row);
        return row;
    }

    // Guests can switch tabs, but cannot focus or edit any value.
    private void Add(UiElement element) => Elements.Add(ReadOnly ? new Frozen(element) : element);

    private void EnableToggles()
    {
        _penalties.Enabled = _overtime.Enabled = !_career && Mode == (int)MatchMode.Minibattle;
        _target.Enabled = _penalties.Enabled && !_conditions;
    }

    /// <summary>Read-only: A, B and Start leave (<see cref="Leave"/>), nothing else does anything.</summary>
    protected override bool Handle(int pad, byte pressed)
    {
        if (!ReadOnly) return false;
        if ((pressed & (PadBits.Left | PadBits.Right)) != 0) Change(1);
        if ((pressed & (PadBits.A | PadBits.B | PadBits.Start)) != 0) Leave?.Invoke();
        return true;
    }

    /// <summary>B on the first row (host) or any of A/B/Start (read-only): back to the draft without a change.</summary>
    public event Action? Leave;

    protected override void OnBack(int pad) => Leave?.Invoke();

    internal override void Command(byte button)
    {
        if (button != PadBits.B) { base.Command(button); return; }
        PlaySound(CancelSound);
        Leave?.Invoke();
    }

    /// <summary>The room's config with the screen's settings.</summary>
    public MatchConfig ToConfig() => MatchConfigs.With(_base, mode: (MatchMode)Mode, overtime: Overtime, penalties: Penalties,
        halfSeconds: Minutes * 60, botSpeed: BotLevelMenu.Level(BotSpeed), humidity: Humidity * 20, viewRule: Views[View],
        shotRule: SettingsMenuScreen.ShotRules[Shots], skillRule: SettingsMenuScreen.SkillRules[Skills],
        simulationFps: SimulationFps, winTarget: WinTarget, goalReplays: GoalReplays,
        replaySeconds: ReplaySeconds, replaySlowdown: ReplaySlowdown, hostTeam: Mode == (int)MatchMode.Minibattle ? (_base.Mode == MatchMode.Minibattle ? _base.HostTeam : 0) : _host, selectSwitch: _select,
        rain: _rain, wind: _wind, surface: (FieldSurface)_surface, lightning: _lightning, tornado: _tornado,
        autobanCount: _career ? _base.AutobanCount : Mode == (int)MatchMode.Minibattle ? _bans : 0);

    private sealed class Frozen : UiElement
    {
        private readonly UiElement _inner;
        public Frozen(UiElement inner) { _inner = inner; Y = inner.Y; }
        public override void Draw(UiCanvas canvas, bool focused) => _inner.Draw(canvas, false);
    }
}
