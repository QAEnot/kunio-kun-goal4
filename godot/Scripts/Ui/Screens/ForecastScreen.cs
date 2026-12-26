using System;
using Kunio.Client.Input;
using Kunio.Game.Content.Text;
using Kunio.Game.Core.Flow;

namespace Kunio.Client.Ui.Screens;

/// <summary>
/// E14.h.4: the locker room's "Погода", the original's weather forecast 02/08 (<c>ClassicMenuScreen8</c>) restyled: the match's weather
/// as set (rain, wind, surface, lightning, tornado) and the puddles of the half to come (developer, 2026-12-02: rain in the first half
/// leaves puddles in the second, more in the third, a sea in the fourth). It only shows; A, B or Start of the captain goes back, as 02/08 does.
/// <para>E18.m: laid out as T358 02/88 (capture <c>locker-27-0288-row3</c>): the title at tile column 12, "Label:" at x 24 and the value at
/// x 192, white, on a 24-px step from y 41 (Влажность поля first), no picture; "Выход" with the marker at the bottom right, the only row.
/// The client's puddles row stays last (a client setting).</para>
/// </summary>
public sealed class ForecastScreen : UiScreen
{
    /// <summary>The puddle levels: <c>$05FB</c> &amp; $F0 / $10 (0 dry … 5 the sea).</summary>
    public const int Levels = 6;

    /// <summary>T358 02/88: the first row, the row step, the label and value columns, the exit's text cell. The rows sit 1 px below the
    /// tile grid (the capture's glyphs start at y 41, 65 …, 209 where the client's other screens have 40), and the exit's marker 2 px left
    /// of its cell (x 198).</summary>
    public const int Top = 41, Step = 24, LabelX = 24, ValueX = 192, ExitX = 208, ExitY = 209;

    private readonly MatchConfig _config;

    /// <param name="half">The half to come, 1-4 (checked; T358 does not show it).</param>
    /// <param name="wetness">The puddle level 0-5 of the half to come.</param>
    public ForecastScreen(Strings text, MatchConfig config, int half, int wetness, int pad) : base(text)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        if (half < 1 || half > 4) throw new ArgumentOutOfRangeException(nameof(half));
        if (wetness < 0 || wetness >= Levels) throw new ArgumentOutOfRangeException(nameof(wetness));
        if (pad < 0 || pad >= PadBindings.Pads) throw new ArgumentOutOfRangeException(nameof(pad));
        Wetness = wetness;
        Owners = 1 << pad;
        Init();
    }

    public int Wetness { get; }

    /// <summary>A, B or Start: back to the locker room.</summary>
    public event Action? Closed;

    protected override void Build()
    {
        Elements.Add(new UiHeader(UiHeader.Ball, icon: null) { Y = 16, X = 96 });    // T358: the ball at y 16, the title 1 px lower
        Elements.Add(new UiHeader(Text["locker.weather"], icon: null) { Y = 17, X = 112 });
        Elements.Add(new Body(this) { Y = Top });
    }

    public override bool Pointer(int x, int y, bool click)
    {
        if (click) Command(PadBits.A);
        return true;
    }

    protected override bool Handle(int pad, byte pressed)
    {
        if ((pressed & (PadBits.A | PadBits.B | PadBits.Start)) != 0) Closed?.Invoke();
        return true;
    }

    private sealed class Body : UiElement
    {
        private readonly ForecastScreen _s;
        public Body(ForecastScreen s) => _s = s;

        public override void Draw(UiCanvas canvas, bool focused)
        {
            Strings t = _s.Text;
            MatchConfig c = _s._config;
            string off = t["weather.off"], light = t["weather.light"], medium = t["weather.medium"], strong = t["weather.strong"];
            string rare = t["weather.rare"], often = t["weather.often"];
            (string, string)[] rows =
            {
                (t["forecast.humidity"], c.Humidity + "%"),
                (t["weather.rain"], new[] { off, light, medium, strong, t["weather.downpour"] }[c.Rain]),
                (t["weather.wind"], new[] { off, light, medium, strong, t["weather.storm"] }[c.Wind]),
                (t["weather.surface"], new[] { t["weather.grass"], t["weather.ground"], t["weather.sand"] }[(int)c.Surface]),
                (t["weather.lightning"], new[] { off, rare, medium, often }[c.Lightning]),
                (t["weather.tornado"], new[] { off, rare, medium, often }[c.Tornado]),
                (t["forecast.puddles"], t[$"forecast.level{_s.Wetness}"]),
            };
            for (int i = 0; i < rows.Length; i++)
            {
                int y = Y + ForecastScreen.Step * i;
                canvas.Text(LabelX, y, rows[i].Item1 + ":", UiColors.Text);
                string value = rows[i].Item2;                               // a long value (Очень много) ends 8 px from the edge
                canvas.Text(Math.Min(ValueX, canvas.Width - 8 - UiCanvas.Measure(value)), y, value, UiColors.Text);
            }
            canvas.Marker(ExitX - 10, ExitY);
            canvas.Text(ExitX, ExitY, t["forecast.exit"], UiColors.Text);
        }
    }
}
