using System.Linq;
using Kunio.Game.Content.Text;

namespace Kunio.Client.Ui;

/// <summary>
/// The kit's test screen (E14.a): three sections like T358's match settings (mUqfcNAjMt) — half time, bot speed, field humidity. E14.d builds
/// the real screen; the values here are only kept in the fields.
/// </summary>
public sealed class UiDemoScreen : UiScreen
{
    public static readonly int[] Minutes = { 2, 3, 4, 5 };

    public UiDemoScreen(Strings text) : base(text) => Init();

    public int HalfTime { get; private set; }
    public int BotSpeed { get; private set; }
    public int Humidity { get; private set; }

    public UiOptionRow HalfTimeRow { get; private set; } = null!;
    public UiOptionRow BotSpeedRow { get; private set; } = null!;
    public UiOptionRow HumidityRow { get; private set; } = null!;

    protected override void Build()
    {
        Strings t = Text;
        Elements.Add(new UiHeader(t["match.half_time"]) { Y = 24 });
        HalfTimeRow = new UiOptionRow(Minutes.Select(m => t.Format("match.minutes", m)), HalfTime) { Y = 48 };
        HalfTimeRow.Changed += v => HalfTime = v;
        Elements.Add(HalfTimeRow);
        Elements.Add(new UiHeader(t["match.bot_speed"]) { Y = 88 });
        BotSpeedRow = new UiOptionRow(Screens.MatchSettingsScreen.BotNames(t), BotSpeed) { Y = 112 };
        BotSpeedRow.X = Screens.MatchSettingsScreen.TileCentre(BotSpeedRow.Width + 8) + 8;
        BotSpeedRow.Changed += v => BotSpeed = v;
        Elements.Add(BotSpeedRow);
        Elements.Add(new UiHeader(t["match.humidity"], rules: true, icon: null) { Y = 152 });
        HumidityRow = new UiOptionRow(Enumerable.Range(0, 6).Select(i => t.Format("match.percent", i * 20)), Humidity) { Y = 176 };
        HumidityRow.Changed += v => Humidity = v;
        Elements.Add(HumidityRow);
    }
}
