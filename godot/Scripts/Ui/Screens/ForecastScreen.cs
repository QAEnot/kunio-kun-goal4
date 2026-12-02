using System;
using Kunio.Client.Input;
using Kunio.Game.Content.Text;
using Kunio.Game.Core.Flow;

namespace Kunio.Client.Ui.Screens;

/// <summary>
/// E14.h.4: the locker room's "Погода", the original's weather forecast 02/08 (<c>ClassicMenuScreen8</c>) restyled: the match's weather
/// as set (rain, wind, surface, lightning, tornado) and the puddles of the half to come (developer, 2026-12-02: rain in the first half
/// leaves puddles in the second, more in the third, a sea in the fourth), with a picture of the field. It only shows; A, B or Start of
/// the captain goes back, as 02/08 does.
/// </summary>
public sealed class ForecastScreen : UiScreen
{
    /// <summary>The puddle levels: <c>$05FB</c> &amp; $F0 / $10 (0 dry … 5 the sea).</summary>
    public const int Levels = 6;

    private static readonly byte[] SurfaceColours = { 0x2A, 0x17, 0x37 };     // grass, earth, sand
    private static readonly (int X, int Y, int W)[] Puddles = { (18, 10, 14), (70, 34, 16), (40, 22, 12), (96, 12, 14), (14, 38, 12), (60, 8, 10), (88, 40, 12), (30, 30, 10) };

    private readonly MatchConfig _config;
    private readonly int _half;

    /// <param name="wetness">The puddle level 0-5 of the half to come.</param>
    public ForecastScreen(Strings text, MatchConfig config, int half, int wetness, int pad) : base(text)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        if (half < 1 || half > 4) throw new ArgumentOutOfRangeException(nameof(half));
        if (wetness < 0 || wetness >= Levels) throw new ArgumentOutOfRangeException(nameof(wetness));
        if (pad < 0 || pad >= PadBindings.Pads) throw new ArgumentOutOfRangeException(nameof(pad));
        _half = half;
        Wetness = wetness;
        Owners = 1 << pad;
        Init();
    }

    public int Wetness { get; }

    /// <summary>A, B or Start: back to the locker room.</summary>
    public event Action? Closed;

    protected override void Build()
    {
        Elements.Add(new UiHeader(Text["locker.weather"]) { Y = 16 });
        Elements.Add(new Body(this) { Y = 36 });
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
            canvas.Centred(Y, t.Format("locker.half", _s._half), UiColors.Text);
            string off = t["weather.off"], light = t["weather.light"], medium = t["weather.medium"], strong = t["weather.strong"];
            string rare = t["weather.rare"], often = t["weather.often"];
            (string, string)[] rows =
            {
                (t["weather.rain"], new[] { off, light, medium, strong, t["weather.downpour"] }[c.Rain]),
                (t["weather.wind"], new[] { off, light, medium, strong, t["weather.storm"] }[c.Wind]),
                (t["weather.surface"], new[] { t["weather.grass"], t["weather.ground"], t["weather.sand"] }[(int)c.Surface]),
                (t["weather.lightning"], new[] { off, rare, medium, often }[c.Lightning]),
                (t["weather.tornado"], new[] { off, rare, medium, often }[c.Tornado]),
                (t["forecast.puddles"], t[$"forecast.level{_s.Wetness}"]),
            };
            for (int i = 0; i < rows.Length; i++)
            {
                int y = Y + 18 + 14 * i;
                canvas.Text(24, y, rows[i].Item1, UiColors.Other);
                canvas.Text(144, y, rows[i].Item2, UiColors.Text);
            }
            Field(canvas, 72, Y + 108, c);
        }

        // The field: its surface, the puddles of the level (the whole field under water at 5), the rain over it.
        private void Field(UiCanvas canvas, int x, int y, MatchConfig c)
        {
            const int w = 112, h = 52;
            int level = _s.Wetness;
            canvas.Fill(x, y, w, h, level == Levels - 1 ? (byte)0x11 : SurfaceColours[(int)c.Surface]);
            if (level < Levels - 1)
                for (int i = 0; i < Math.Min(Puddles.Length, level * 2); i++)
                {
                    var (px, py, pw) = Puddles[i];
                    canvas.Fill(x + px + 2, y + py, pw - 4, 1, 0x21);              // a small oval
                    canvas.Fill(x + px, y + py + 1, pw, 3, 0x21);
                    canvas.Fill(x + px + 2, y + py + 4, pw - 4, 1, 0x21);
                }
            canvas.Frame(x, y, w, h, UiColors.Text);
            canvas.Fill(x + w / 2, y, 1, h, UiColors.Text);
            canvas.Frame(x, y + h / 2 - 10, 10, 20, UiColors.Text);
            canvas.Frame(x + w - 10, y + h / 2 - 10, 10, 20, UiColors.Text);
            for (int i = 0; i < c.Rain * 12; i++)                               // rain: short streaks, more with the level
            {
                int rx = x + 4 + i * 37 % (w - 8), ry = y + 2 + i * 23 % (h - 6);
                canvas.Fill(rx, ry, 1, 3, 0x31);
            }
        }
    }
}
