using System;
using Kunio.Game.Content.Text;
using Kunio.Game.Core.Flow;

namespace Kunio.Client.Ui.Screens;

/// <summary>
/// E14.e: the weather after T358 (NamXgpiFwh): rain and wind in 5 levels (off to maximum), the field surface (grass, ground, sand), lightning and
/// tornado (off, rare, medium, often); defaults off and ground (developer, 2026-12-01). Player 1; Start gives <see cref="ToConfig"/>, B goes back.
/// </summary>
public sealed class WeatherScreen : UiScreen
{
    private readonly MatchConfig _base;

    public WeatherScreen(Strings text, MatchConfig config) : base(text)
    {
        _base = config ?? throw new ArgumentNullException(nameof(config));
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
        Elements.Add(new UiLabel("♥ " + t["weather.title"] + " ♥") { Y = 8 });
        string off = t["weather.off"], light = t["weather.light"], medium = t["weather.medium"], strong = t["weather.strong"];
        string rare = t["weather.rare"], often = t["weather.often"];
        Row(t["weather.rain"], 28, new[] { off, light, medium, strong, t["weather.downpour"] }, Rain, v => Rain = v);
        Row(t["weather.wind"], 62, new[] { off, light, medium, strong, t["weather.storm"] }, Wind, v => Wind = v);
        Row(t["weather.surface"], 96, new[] { t["weather.grass"], t["weather.ground"], t["weather.sand"] }, Surface, v => Surface = v);
        Row(t["weather.lightning"], 130, new[] { off, rare, medium, often }, Lightning, v => Lightning = v);
        Row(t["weather.tornado"], 164, new[] { off, rare, medium, often }, Tornado, v => Tornado = v);
        Elements.Add(new UiLabel(t["weather.start"], UiColors.Other) { Y = 200 });
        Elements.Add(new MessageLine(this) { Y = 212 });
    }

    private void Row(string header, int y, string[] values, int selected, Action<int> changed)
    {
        Elements.Add(new UiHeader(header, icon: null, rules: true) { Y = y });
        var row = new UiOptionRow(values, selected) { Y = y + 14 };
        row.Changed += v => { changed(v); Message = null; };
        Elements.Add(row);
    }

    public MatchConfig ToConfig() => MatchConfigs.With(_base, rain: Rain, wind: Wind, surface: (FieldSurface)Surface, lightning: Lightning,
        tornado: Tornado);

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
