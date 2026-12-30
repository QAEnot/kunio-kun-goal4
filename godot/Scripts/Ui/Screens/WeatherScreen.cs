using System;
using Kunio.Game.Content.Text;
using Kunio.Game.Core.Flow;

namespace Kunio.Client.Ui.Screens;

/// <summary>
/// E14.e: the weather after T358 (NamXgpiFwh): rain and wind in 5 levels (off to maximum), the field surface (grass, ground, sand), lightning and
/// tornado (off, rare, medium, often); defaults off and ground (developer, 2026-12-01). The host captain steers. Start gives <see cref="ToConfig"/>, B goes back.
/// <para>E18.i: the layout of T358's 02/86 page 2 (capture <c>menus-28</c>, client y = NES y − 8): the title at y 16; block k (0-4) has its
/// heading at y 48 + 32k and its values 16 lower; headings and values on the tile left of the centre (values from x 16 at least); the
/// dotted rules 3 lines down on odd pixels, stepped: from x 1 + 8k to 8 left of the heading and from 8 right of it to x 255 − 8k.</para>
/// </summary>
public sealed class WeatherScreen : UiScreen
{
    private readonly MatchConfig _base;

    public WeatherScreen(Strings text, MatchConfig config) : base(text)
    {
        _base = config ?? throw new ArgumentNullException(nameof(config));
        Owners = 1 << Kunio.Client.Input.LocalHumans.SettingsPad(config);
        Rain = config.Rain;
        Wind = config.Wind;
        Surface = (int)config.Surface;
        Lightning = config.Lightning;
        Tornado = config.Tornado;
        Init();
    }

    public int Rain { get; private set; }
    public int Wind { get; private set; }
    public int Surface { get; private set; }
    public int Lightning { get; private set; }
    public int Tornado { get; private set; }

    /// <summary>B pressed.</summary>
    public event Action? GoBack;

    protected override void OnBack(int pad) => GoBack?.Invoke();

    /// <summary>Shown under the rows when the match could not start.</summary>
    public string? Message { get; set; }

    protected override void Build()
    {
        Strings t = Text;
        if (_base.Mode == MatchMode.Minibattle)
            Elements.Add(new UiLabel(t.Format("menu.left_team", _base.HostTeam + 1), UiColors.Tab) { Y = 4 });
        string title = "♥ " + t["weather.title"] + " ♥";
        Elements.Add(new UiLabel(title) { Y = 16, X = MatchSettingsScreen.TileCentre(title) });
        string off = t["weather.off"], light = t["weather.light"], medium = t["weather.medium"], strong = t["weather.strong"];
        string rare = t["weather.rare"], often = t["weather.often"];
        Row(t["weather.rain"], 0, new[] { off, light, medium, strong, t["weather.downpour"] }, Rain, v => Rain = v);
        Row(t["weather.wind"], 1, new[] { off, light, medium, strong, t["weather.storm"] }, Wind, v => Wind = v);
        Row(t["weather.surface"], 2, new[] { t["weather.grass"], t["weather.ground"], t["weather.sand"] }, Surface, v => Surface = v);
        Row(t["weather.lightning"], 3, new[] { off, rare, medium, often }, Lightning, v => Lightning = v);
        Row(t["weather.tornado"], 4, new[] { off, rare, medium, often }, Tornado, v => Tornado = v);
        Elements.Add(new MessageLine(this) { Y = 212 });
    }

    private void Row(string header, int block, string[] values, int selected, Action<int> changed)
    {
        int y = 48 + 32 * block;
        Elements.Add(new Heading(header, block) { Y = y });
        var row = new UiOptionRow(values, selected) { Y = y + 16 };
        row.X = Math.Max(16, MatchSettingsScreen.TileCentre(row.Width));
        row.Changed += v => { changed(v); Message = null; };
        Elements.Add(row);
    }

    public MatchConfig ToConfig() => MatchConfigs.With(_base, rain: Rain, wind: Wind, surface: (FieldSurface)Surface, lightning: Lightning,
        tornado: Tornado);

    /// <summary>E18.i: a block's heading between its stepped dotted rules.</summary>
    private sealed class Heading : UiElement
    {
        private readonly string _text;
        private readonly int _block;
        public Heading(string text, int block) { _text = text; _block = block; }

        public override void Draw(UiCanvas canvas, bool focused)
        {
            int x = MatchSettingsScreen.TileCentre(_text), w = UiCanvas.Measure(_text);
            canvas.Text(x, Y, _text, UiColors.Text);
            canvas.Dots(1 + 8 * _block, x - 8, Y + 3, UiColors.Text);
            canvas.Dots(x + w + 9, canvas.Width - 8 * _block, Y + 3, UiColors.Text);
        }
    }

    private sealed class MessageLine : UiElement
    {
        private readonly WeatherScreen _s;
        public MessageLine(WeatherScreen s) => _s = s;

        public override void Draw(UiCanvas canvas, bool focused)
        {
            if (_s.Message is string m) canvas.Centred(Y, m.Length > 31 ? m.Substring(0, 31) : m, UiColors.Used);
        }
    }
}
