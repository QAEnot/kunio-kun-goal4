using System;
using System.Linq;
using Kunio.Client.Input;
using Kunio.Game.Content.Text;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;

namespace Kunio.Client.Ui.Screens;

/// <summary>
/// E5.s: the netplay room's match settings, one screen in the game's UI kit: the mode (as the main menu: Minibattle with +penalties and
/// +overtime, PK tournament, PK training), the half time (1-10 min), bot speed, humidity, the view rule (16:9 / 4:3), the super shots
/// (original / hack) and the skills (original / hack, E32.f). The host edits it (Start or A on the last row: <see cref="Started"/> with <see cref="ToConfig"/>; B on the first row
/// leaves); for the others it is <see cref="ReadOnly"/>: the room's settings, any of A/B/Start leaves. Every other field of the config
/// (humans, teams, line-ups, weather...) is kept from the one given.
/// </summary>
public sealed class RoomSettingsScreen : UiScreen
{
    public const int ValuesX = 104, LabelX = 16;
    public static readonly ClassicViewRule[] Views = { ClassicViewRule.Wide, ClassicViewRule.Classic };

    private MatchConfig _base;

    public RoomSettingsScreen(Strings text, MatchConfig config, bool readOnly = false) : base(text)
    {
        ReadOnly = readOnly;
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
    public int SimulationFps { get; private set; }

    public UiOptionGrid ModeGrid { get; private set; } = null!;
    public UiOptionRow HalfRow { get; private set; } = null!;
    public UiOptionRow ViewRow { get; private set; } = null!;
    public UiOptionRow RateRow { get; private set; } = null!;

    /// <summary>The settings shown (a read-only screen follows the room's config; nothing happens when they are the same).</summary>
    public void Show(MatchConfig config)
    {
        if (config is null) throw new ArgumentNullException(nameof(config));
        if (ReferenceEquals(config, _base)) return;
        _base = config;
        Take(config);
        Relabel(Text);
    }

    private void Take(MatchConfig c)
    {
        Mode = (int)c.Mode;
        Penalties = c.Penalties;
        Overtime = c.Overtime;
        Minutes = Math.Clamp(c.HalfSeconds / 60, MatchSettingsScreen.MinMinutes, MatchSettingsScreen.MaxMinutes);
        BotSpeed = (int)c.BotSpeed;
        Humidity = Math.Clamp(c.Humidity / 20, 0, 5);
        View = Math.Max(0, Array.IndexOf(Views, c.ViewRule));
        Shots = c.ShotRule == ShotRule.Hack ? 1 : 0;
        SimulationFps = c.SimulationFps;
        Skills = c.SkillRule == SkillRule.Hack ? 1 : 0;
    }

    protected override void Build()
    {
        Strings t = Text;
        Elements.Add(new UiHeader(t["net.settings.title"]) { Y = 16 });

        Elements.Add(new UiLabel(t["menu.mode"], UiColors.Other) { Y = 40, X = LabelX });
        ModeGrid = new UiOptionGrid(new[] { (t["menu.minibattle"], 24, 56), (t["menu.pk_tournament"], 136, 56), (t["menu.pk_training"], 136, 64) },
            Mode) { Y = 56, Bright = true };
        ModeGrid.Changed += v => { Mode = v; EnableToggles(); };
        Add(ModeGrid);
        _penalties = new UiToggle(t["menu.penalties"], Penalties, 32) { Y = 64 };
        _penalties.Changed += v => Penalties = v;
        Add(_penalties);
        _overtime = new UiToggle(t["menu.overtime"], Overtime, 32) { Y = 72 };
        _overtime.Changed += v => Overtime = v;
        Add(_overtime);
        EnableToggles();

        int min = MatchSettingsScreen.MinMinutes, max = MatchSettingsScreen.MaxMinutes;
        HalfRow = Row(96, t["net.settings.half"], Enumerable.Range(min, max - min + 1).Select(m => m.ToString()), Minutes - min, v => Minutes = v + min);
        Row(112, t["net.settings.bots"], new[] { t["match.bot.normal"], t["match.bot.medium"], t["match.bot.hard"] }, BotSpeed, v => BotSpeed = v);
        Row(128, t["net.settings.humidity"], Enumerable.Range(0, 6).Select(i => (i * 20).ToString()), Humidity, v => Humidity = v);
        ViewRow = Row(144, t["net.settings.view"], new[] { t["net.settings.view.wide"], t["net.settings.view.classic"] }, View, v => View = v);
        Row(160, t["net.settings.shots"], new[] { t["net.settings.shots.original"], t["net.settings.shots.hack"] }, Shots, v => Shots = v);
        Row(176, t["net.settings.skills"], new[] { t["net.settings.shots.original"], t["net.settings.shots.hack"] }, Skills, v => Skills = v);

        int[] rates = SettingsMenuScreen.SimulationRates;
        RateRow = Row(192, t["settings.simulation_fps"], rates.Select(f => f.ToString()), Array.IndexOf(rates, SimulationFps), i => SimulationFps = rates[i]);
        Elements.Add(new UiLabel(t[ReadOnly ? "net.settings.host_only" : "net.settings.hint"], UiColors.Dim) { Y = 208 });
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

    // A read-only screen shows the values without a focus (nothing focusable: no marker, no steps).
    private void Add(UiElement element) => Elements.Add(ReadOnly ? new Frozen(element) : element);

    private void EnableToggles() => _penalties.Enabled = _overtime.Enabled = Mode == (int)MatchMode.Minibattle;

    /// <summary>Read-only: A, B and Start leave (<see cref="Leave"/>), nothing else does anything.</summary>
    protected override bool Handle(int pad, byte pressed)
    {
        if (!ReadOnly) return false;
        if ((pressed & (PadBits.A | PadBits.B | PadBits.Start)) != 0) Leave?.Invoke();
        return true;
    }

    /// <summary>B on the first row (host) or any of A/B/Start (read-only): back to the draft without a change.</summary>
    public event Action? Leave;

    protected override void OnBack(int pad) => Leave?.Invoke();

    /// <summary>The room's config with the screen's settings.</summary>
    public MatchConfig ToConfig() => MatchConfigs.With(_base, mode: (MatchMode)Mode, overtime: Overtime, penalties: Penalties,
        halfSeconds: Minutes * 60, botSpeed: (Kunio.Game.Core.Flow.BotSpeed)BotSpeed, humidity: Humidity * 20, viewRule: Views[View],
        shotRule: Shots == 1 ? ShotRule.Hack : ShotRule.Original, skillRule: Skills == 1 ? SkillRule.Hack : SkillRule.Original,
        simulationFps: SimulationFps);

    private sealed class Frozen : UiElement
    {
        private readonly UiElement _inner;
        public Frozen(UiElement inner) { _inner = inner; Y = inner.Y; }
        public override void Draw(UiCanvas canvas, bool focused) => _inner.Draw(canvas, false);
    }
}
