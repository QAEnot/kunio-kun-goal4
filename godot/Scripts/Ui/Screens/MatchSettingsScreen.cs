using System;
using System.Linq;
using Kunio.Game.Content.Text;
using Kunio.Game.Core.Flow;

namespace Kunio.Client.Ui.Screens;

/// <summary>
/// E14.d: match settings after T358 (mUqfcNAjMt): half time 2 / 3 / 4 min or a value of one's own (2-10 min, developer 2026-12-01), bot speed
/// Normal / Fast / Turbo, the field's start humidity 0-100 % in steps of 20. Player 1 steers; Start gives <see cref="ToConfig"/>, B goes back.
/// The own value: A on it starts editing (a dotted line under the digits), left/right change the minutes; A ends and moves on, B ends.
/// B goes to the previous row; on the first one (and not editing) back to team select.
/// </summary>
public sealed class MatchSettingsScreen : UiScreen
{
    public static readonly int[] Fixed = { 2, 3, 4 };
    public const int MinMinutes = MatchConfig.MinHalfSeconds / 60, MaxMinutes = MatchConfig.MaxHalfSeconds / 60;

    private readonly MatchConfig _base;

    public MatchSettingsScreen(Strings text, MatchConfig config) : base(text)
    {
        _base = config ?? throw new ArgumentNullException(nameof(config));
        int minutes = Math.Clamp(config.HalfSeconds / 60, MinMinutes, MaxMinutes);
        HalfChoice = Array.IndexOf(Fixed, minutes) is int i && i >= 0 ? i : Fixed.Length;
        Custom = HalfChoice == Fixed.Length ? minutes : 5;
        BotSpeed = (int)config.BotSpeed;
        Humidity = config.Humidity / 20;
        Init();
    }

    /// <summary>0-2: the fixed lengths, 3: <see cref="Custom"/>.</summary>
    public int HalfChoice { get; private set; }
    public int Custom { get; private set; }
    public int BotSpeed { get; private set; }
    public int Humidity { get; private set; }

    public int Minutes => HalfChoice < Fixed.Length ? Fixed[HalfChoice] : Custom;

    public HalfTimeRow HalfRow { get; private set; } = null!;
    public UiOptionRow BotRow { get; private set; } = null!;
    public UiOptionRow HumidityRow { get; private set; } = null!;

    /// <summary>B pressed on the first row, nothing being edited.</summary>
    public event Action? GoBack;

    protected override void Build()
    {
        Strings t = Text;
        Elements.Add(new UiHeader(t["match.half_time"]) { Y = 24 });
        HalfRow = new HalfTimeRow(this) { Y = 48 };
        Elements.Add(HalfRow);
        Elements.Add(new UiHeader(t["match.bot_speed"]) { Y = 88 });
        BotRow = new UiOptionRow(new[] { t["match.bot.normal"], t["match.bot.fast"], t["match.bot.turbo"] }, BotSpeed) { Y = 112 };
        BotRow.Changed += v => BotSpeed = v;
        Elements.Add(BotRow);
        Elements.Add(new UiHeader(t["match.humidity"]) { Y = 152 });
        HumidityRow = new UiOptionRow(Enumerable.Range(0, 6).Select(i => t.Format("match.percent", i * 20)), Humidity) { Y = 176 };
        HumidityRow.Changed += v => Humidity = v;
        Elements.Add(HumidityRow);
        Elements.Add(new UiLabel(t["settings.start"], UiColors.Other) { Y = 204 });
    }

    protected override void OnBack(int pad) => GoBack?.Invoke();

    public MatchConfig ToConfig() => MatchConfigs.With(_base, halfSeconds: Minutes * 60, botSpeed: (Kunio.Game.Core.Flow.BotSpeed)BotSpeed,
        humidity: Humidity * 20);

    /// <summary>The half time row: three fixed values and the own one, which A edits.</summary>
    public sealed class HalfTimeRow : UiElement
    {
        private readonly MatchSettingsScreen _s;
        public HalfTimeRow(MatchSettingsScreen s) => _s = s;

        public bool Editing { get; set; }

        public override bool Focusable => true;

        public override bool Step(int delta)
        {
            if (Editing)
            {
                int m = Math.Clamp(_s.Custom + delta, MinMinutes, MaxMinutes);
                if (m == _s.Custom) return false;
                _s.Custom = m;
                return true;
            }
            int c = Math.Clamp(_s.HalfChoice + delta, 0, Fixed.Length);
            if (c == _s.HalfChoice) return false;
            _s.HalfChoice = c;
            return true;
        }

        // A on the own value starts the editor; A in the editor ends it and lets the focus move on.
        public override bool Activate()
        {
            if (Editing) { Editing = false; return false; }
            if (_s.HalfChoice != Fixed.Length) return false;
            Editing = true;
            return true;
        }

        public override bool Cancel()
        {
            if (!Editing) return false;
            Editing = false;
            return true;
        }

        public override void Draw(UiCanvas canvas, bool focused)
        {
            Strings t = _s.Text;
            string[] values = Fixed.Select(m => t.Format("match.minutes", m)).Append(t.Format("match.minutes", _s.Custom)).ToArray();
            int width = values.Sum(UiCanvas.Measure) + 8 * (values.Length - 1), x = (canvas.Width - width) / 2;
            for (int i = 0; i < values.Length; i++)
            {
                int w = UiCanvas.Measure(values[i]);
                canvas.Text(x, Y, values[i], i == _s.HalfChoice ? UiColors.Text : UiColors.Other);
                if (i == _s.HalfChoice && focused)
                {
                    int digits = UiCanvas.Measure(_s.Custom.ToString());
                    if (Editing) canvas.Dots(x, x + digits, Y + 9, UiColors.Text);           // the digit being edited
                    else canvas.Dots(x, x + w, Y + 9, UiColors.Text);
                }
                x += w + 8;
            }
        }
    }
}
