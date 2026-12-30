using System;
using System.Linq;
using Kunio.Client.Boot;
using Kunio.Client.Input;
using Kunio.Client.Settings;
using Kunio.Client.Ui;
using Kunio.Client.Ui.Screens;
using Kunio.Game.Content.Packs;
using Kunio.Game.Content.Text;
using Kunio.Game.Core.Flow;

namespace Kunio.Client.Net;

public partial class NetBotsView : UiScreenView
{
    public NetWishes Wishes { get; set; } = null!;
    public event Action? Close;
    protected override byte Tune => 0;

    protected override UiScreen CreateScreen(ClientSettings settings)
    {
        int team = NetSession.SideOf(Wishes.Client.HumanNumber);
        MatchConfig config = Wishes.Client.Lobby!.Config;
        var screen = new BotScreen(ClientText.For(settings), config, team, Wishes.Lineup ?? config.Lineup(team), Wishes.Bots);
        screen.Save += levels =>
        {
            Wishes.Bots = levels;
            Close?.Invoke();
        };
        screen.Cancel += () => Close?.Invoke();
        return screen;
    }

    private sealed class BotScreen : UiScreen
    {
        private readonly MatchConfig _config;
        private readonly TeamLineup _lineup;
        private readonly int _team;
        private readonly byte[] _levels = new byte[TeamLineup.Positions];
        public event Action<byte[]>? Save;
        public event Action? Cancel;

        public BotScreen(Strings text, MatchConfig config, int team, TeamLineup lineup, byte[]? pending) : base(text)
        {
            _config = config;
            _team = team;
            _lineup = lineup;
            for (int p = 0; p < _levels.Length; p++) _levels[p] = pending?[p] ?? config.BotLevels.Code(team, p);
            Started += _ => Save?.Invoke(_levels);
            Init();
        }

        protected override void Build()
        {
            string[] names = BotLevelMenu.Names(Text);
            string shared = Text["net.bots.default"];
            string[] options = [shared, .. names];
            Elements.Add(new UiHeader(Text["net.settings.bots"] + "   " + Text.Format("menu.team", _team + 1)) { Y = 8 });
            Elements.Add(new UiLabel(shared + "   " + BotLevelMenu.Name(Text, _config.BotSpeed), UiColors.Tab) { Y = 29 });
            var rows = new UiValueRow[_levels.Length];
            var all = new UiValueRow(Text["net.bots.all"], options.Append(Text["net.bots.mixed"])) { Y = 51 };
            Elements.Add(all);
            int previous = 0;
            void Refresh()
            {
                int level = -1;
                for (int p = 0; p < rows.Length; p++)
                    if (rows[p].Enabled) level = level < 0 || level == rows[p].Selected ? rows[p].Selected : options.Length;
                all.Enabled = level >= 0;
                all.Selected = previous = level;
            }

            for (int p = 0; p < rows.Length; p++)
            {
                int pos = p;
                int human = _lineup.Controllers[p];
                string id = T358Names.Id(_config.Team(_team), _lineup.Characters[p]);
                string name = Text[id] == id ? "" : Text[id];
                string role = p == 5 ? Text["tactics.role.gk"] + " " : "";
                string label = $"{TeamLineup.PositionNumber(_team, p)} {role}{name}";
                while (UiCanvas.Measure(label) > 108) label = label[..^1];
                var row = human == 0 ? new UiValueRow(label, options, BotLevelMenu.OverrideIndex(_levels[p]))
                    : new UiValueRow(label, new[] { Text["net.bots.human"] + " " + human }) { Enabled = false };
                row.Y = 72 + p * 17;
                row.Changed += value => { _levels[pos] = BotLevelMenu.OverrideCode(value); Refresh(); };
                Elements.Add(rows[p] = row);
            }
            Refresh();
            all.Changed += value =>
            {
                if (value == options.Length) value = all.Selected = previous == 0 ? options.Length - 1 : 0;
                previous = value;
                for (int p = 0; p < rows.Length; p++)
                {
                    if (!rows[p].Enabled) continue;
                    rows[p].Selected = value;
                    _levels[p] = BotLevelMenu.OverrideCode(value);
                }
            };
            var apply = new UiActionRow(Text["ui.apply"]) { Y = 183 };
            apply.Chosen += () => Save?.Invoke(_levels);
            Elements.Add(apply);
            Elements.Add(new UiLabel(Text["net.settings.hint"], UiColors.Tab) { Y = 208 });
        }

        protected override bool Handle(int pad, byte pressed)
        {
            if ((pressed & PadBits.B) == 0) return false;
            Cancel?.Invoke();
            return true;
        }
    }
}
