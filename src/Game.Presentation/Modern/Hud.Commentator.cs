using System;
using System.Collections.Generic;
using System.Globalization;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Core.Sprites;

namespace Kunio.Game.Presentation.Modern
{
    public sealed partial class Hud
    {
        private readonly Commentary _commentary = new Commentary();
        private readonly Dictionary<Commentary.Expression, byte[]> _portraits = new Dictionary<Commentary.Expression, byte[]>();
        private readonly Func<string, string>? _translate;
        internal const int PortraitWidth = 20, PortraitHeight = 22;
        internal const byte Accent = 0x28, Studio = 0x1C;

        public void BindCommentary(string situation, CommentatorTrack track) => _commentary.Bind(situation, track);
        public void BindCommentaryVariants(string situation, CommentatorTrack[] tracks) => _commentary.BindVariants(situation, tracks);

        /// <summary>Detached editable copy in the workshop palette (zero reserved for erasure).</summary>
        public byte[] CommentatorPortrait(int pose)
        {
            var result = new byte[PortraitWidth * PortraitHeight];
            if (_portraits.TryGetValue((Commentary.Expression)pose, out var pixels))
                for (int i = 0; i < pixels.Length; i++) result[i] = (byte)(pixels[i] + 1);
            return result;
        }

        /// <summary>Network-only lookup by human number.</summary>
        public Func<int, string?>? PlayerName { get; set; }
        /// <summary>Optional custom team names by RAM side and character within the team.</summary>
        public Func<int, int, string?>? CustomPlayerName { get; set; }
        internal string? ActorName { get; private set; }
        internal string CurrentCall => _commentary.Caption;
        private int[] _nameElements = Array.Empty<int>();

        // E33.c: local T358 CHR 1:$51, four 4-tile columns in a 16-tile stride.
        // Match the supplied sheet's top row, cropped above the skirt. Slot 0 shows the studio.
        private void LoadPortraits(T358SpriteImage image)
        {
            void Pose(Commentary.Expression expression, int column)
            {
                var pixels = new byte[PortraitWidth * PortraitHeight];
                ReadOnlySpan<byte> colours = stackalloc byte[]
                {
                    Studio, Backdrop, Text, 0x15, 0x05, 0x12, 0x21, 0x37,
                    0x27, 0x17, 0x00, 0x10, 0x3C, Accent, 0x17, Backdrop
                };
                for (int y = 0; y < PortraitHeight; y++)
                    for (int x = 0; x < PortraitWidth; x++)
                    {
                        int sx = column * 32 + 3 + x, sy = 6 + y;
                        int tile = image.CommentatorSheet + ((sy >> 3) * 16 + (sx >> 3)) * 32;
                        pixels[y * PortraitWidth + x] = colours[image.Pixel(tile, sy & 7, sx & 7)];
                    }
                _portraits.Add(expression, pixels);
            }
            Pose(Commentary.Expression.Watching, 0);
            Pose(Commentary.Expression.Speaking, 2);
            Pose(Commentary.Expression.Delighted, 1);
            Pose(Commentary.Expression.Surprised, 3);

            // Authored at the original sprite scale. The rows below touch just the eyes,
            // brows, mouth and cheeks. A blank leaves the underlying pose intact.
            void Detail(Commentary.Expression expression, int column, int x, int y, params string[] rows)
            {
                Pose(expression, column);
                byte[] pixels = _portraits[expression];
                for (int r = 0; r < rows.Length; r++)
                    for (int i = 0; i < rows[r].Length; i++)
                    {
                        char ink = rows[r][i];
                        if (ink == ' ') continue;
                        pixels[(y + r) * PortraitWidth + x + i] = ink switch
                        {
                            '#' => Backdrop, '*' => Accent, '+' => Text, '.' => 0x37, _ => 0x26
                        };
                    }
            }
            Detail(Commentary.Expression.Blinking, 0, 4, 8, "......", "##..##");
            Detail(Commentary.Expression.Nervous, 0, 4, 8, "++..++", "+#..#+", "..##..", "..##..");
            Detail(Commentary.Expression.Grinning, 0, 3, 7, " #    # ", "#.#..#.#", " ... .. ",
                " rr..rr ", "  ++++  ", "   ##   ");
            Detail(Commentary.Expression.Dazzled, 2, 3, 7, " *    * ", "*+*..*+*", " *    * ", "  .##.  ", "  .rr.  ");
            Detail(Commentary.Expression.Furious, 0, 3, 7, "##    ##", " +#..#+ ", " +#..#+ ", "  ....  ", "  .##.  ", "  #..#  ");
            Detail(Commentary.Expression.BitingLip, 0, 3, 7, " ##  ## ", " +#..#+ ", " ++..++ ", " .####. ", " .++++. ", "  ####  ");
            Detail(Commentary.Expression.Screaming, 0, 3, 7, " ++  ++ ", " ##..## ", " ++..++ ", "r.####.r", " .#rr#. ", "  ####  ");
            Detail(Commentary.Expression.Relieved, 0, 3, 7, " ..  .. ", " ...... ", " ##..## ", "rr....rr", " .#..#. ", "  .##.  ");
            Detail(Commentary.Expression.Stunned, 0, 3, 7, "+++  +++", "+#+..+#+", "+++..+++", " ...... ", " .####. ", "  ....  ");
        }

        /// <summary>Call once after a displayed, unpaused match step. Rendering multiple NMIs does not advance the face.</summary>
        public void Advance(ReadOnlySpan<byte> ram, IReadOnlyList<MatchFact> facts, HumanControl? humans = null, int? shootoutKick = null,
            MatchRules? rules = null)
        {
            var image = new ClassicMatchState(ram);
            var board = image.Scoreboard;
            bool shootout = image.Shootout;
            var setup = Commentary.Restart.None;
            if (image.Subscreen == 1)
            {
                if (shootout || image.Restart == ClassicKickoffSetup.PenaltyRestart) setup = Commentary.Restart.Penalty;
                else if (image.Restart != 0) setup = Commentary.Restart.FreeKick;
            }
            int margin = board.Goals(0) - board.Goals(1);
            if (margin < 0) margin = -margin;
            int seconds = !shootout && (image.Subscreen == 2 || image.Subscreen == 3 || image.Subscreen == 6)
                ? board.Regulation.Seconds : -1;
            var whistle = Commentary.Whistle.None;
            if (image.Screen == 0 && image.Subscreen == 3)
            {
                // 07:D77E and 07:C89C. A shootout catch also writes $40.
                if (!shootout && image.Flags == 0x40)
                    whistle = BannerFor(ram) switch
                    {
                        MatchBanner.GameSet => Commentary.Whistle.Final,
                        MatchBanner.Shootout => Commentary.Whistle.Penalties,
                        _ => Commentary.Whistle.Interval
                    };
                // Penalties.Setup compares completed pairs. Give the last kick its own call first.
                else if (shootout && shootoutKick is int kick && kick >= Penalties.Kicks - 1 &&
                    (kick & 1) != 0 && margin != 0 && image.SceneTimer >= 14)
                    whistle = Commentary.Whistle.Final;
            }
            int kicker = !shootout && setup == Commentary.Restart.Penalty ? ClassicKickoffSetup.PenaltyKicker(ram, humans) : image.ShootoutCounter;
            // Same live ownership test as MatchReferee.Record. $04D6 alone also retains the last touch.
            var field = image.Fields;
            int movement = field.Ball.Movement & 0x7F;
            int carrier = !shootout && field.OnField && image.Flags == 0 && movement != 0x10 ? field.Carrier : -1;
            // ClassicBallCarry (06:8D6A) and the planar velocity test in ClassicGroundMovement.
            bool dribbling = carrier >= 0 && movement == 3 &&
                (field.Player(carrier).VelocityX | field.Player(carrier).VelocityY) != 0;
            _commentary.Advance(board.HalfIndex, board.ShowLoss, facts, setup, kicker, seconds, margin, whistle, carrier, dribbling, shootout);
            if (_commentary.Speaking && _commentary.Age != 0) return;
            ActorName = null;
            int actor = _commentary.Actor;
            if ((uint)actor >= 12) return;
            string? name = NetworkName(ram, humans, shootout, actor);
            if (_commentary.CallingPossession && string.IsNullOrWhiteSpace(name))
            {
                int side = actor & 1;
                var (team, character) = Teams.FromEngine(new ClassicImageReader(ram).Team(side).Identity, image.RosterIndex(actor) % 12);
                string key = $"player.{team}.{character}";
                name = CustomPlayerName?.Invoke(side, character) ?? _translate?.Invoke(key);
                if (string.IsNullOrWhiteSpace(name) || name == key)
                    name = $"#{HumanMarkers.Number(actor, rules, Teams.Number(team, character))}";
            }
            if (string.IsNullOrWhiteSpace(name)) return;
            ActorName = name.Trim();
            _nameElements = StringInfo.ParseCombiningCharacters(ActorName);
        }

        private string? NetworkName(ReadOnlySpan<byte> ram, HumanControl? humans, bool shootout, int actor)
        {
            var image = new ClassicMatchState(ram);
            if (PlayerName == null || ClassicPadWindow.IsCpu(ram, actor)) return null;
            Span<int> owners = stackalloc int[12];
            HumanMarkers.Fill(ram, humans, PadHumans, owners);
            int human = owners[actor];
            if (shootout && humans != null && (actor & 1) != (image.ShootoutCounter & 1))
                human = actor >= 10 ? Penalties.KeeperHuman(humans, actor & 1) : 0;
            return human == 0 ? null : PlayerName(human);
        }

        private void DrawName(Span<byte> canvas, int width, int centre, int y, int cells)
        {
            if (ActorName == null) return;
            int count = Clamp(_nameElements.Length, 0, cells);
            // Hold the beginning, then slide to the end. Never split a text element.
            int start = (_nameElements.Length - count) * Clamp(_commentary.Age - 4, 0, 16) / 16;
            int end = start + count == _nameElements.Length ? ActorName.Length : _nameElements[start + count];
            Draw(canvas, width, centre - 4 * count, y, ActorName.Substring(_nameElements[start], end - _nameElements[start]), Accent);
        }

        private void CaptionLines(Span<byte> canvas, int width, int centre, int y, string call, int cells)
        {
            if (_commentary.Current.Line is CommentatorTrack.Cue cue && cue.First.Length > 0)
            {
                CallLine(canvas, width, centre, y - (cue.Second.Length == 0 ? 4 : 9), cue.First, cells);
                if (cue.Second.Length != 0) CallLine(canvas, width, centre, y + 1, cue.Second, cells);
                return;
            }
            if (call.Length <= cells) CallLine(canvas, width, centre, y - 4, call, cells);
            else
            {
                int split = call.LastIndexOf(' ', cells);
                if (split < 1) split = cells;
                CallLine(canvas, width, centre, y - 9, call.Substring(0, split), cells);
                CallLine(canvas, width, centre, y + 1, call.Substring(split).TrimStart(), cells);
            }
        }

        private void CallLine(Span<byte> canvas, int width, int centre, int y, string line, int cells)
        {
            if (line.Length > cells) line = line.Substring(0, cells);
            if (cells != 8 || line.Length != 8)
            {
                Draw(canvas, width, centre - 4 * line.Length, y, line, Text);
                return;
            }

            // Eight cells in the 60 px compact box. Trim spare columns before
            // narrowing a glyph, keeping a clear gap even beside wide letters like Ф.
            Span<byte> strip = stackalloc byte[64 * 8];
            strip.Clear();
            Draw(strip, 64, 0, 0, line, Text);
            Span<int> columns = stackalloc int[64];
            int count = 0;
            bool gap = false;
            for (int x = 0; x < 64; x++)
            {
                bool blank = true;
                for (int r = 0; r < 8; r++) blank &= strip[r * 64 + x] == 0;
                if (!blank || !gap || count + 64 - x <= 58) columns[count++] = x;
                gap = blank;
            }
            int length = count > 58 ? 58 : count;
            for (int x = 0; x < length; x++)
                for (int r = 0; r < 8; r++)
                    if (strip[r * 64 + columns[x * count / length]] != 0)
                        canvas[(y + r) * width + centre - length / 2 + x] = Text;
        }

        private void Accents(Span<byte> canvas, int width, int x, int y, int scale)
        {
            // The portrait has three extra studio pixels on either side. Each accent
            // occupies a 5 × 5 cell and moves by one source pixel on a speech beat.
            int dy = _commentary.Beat & 1;
            switch (_commentary.Face)
            {
                case Commentary.Expression.Nervous:
                case Commentary.Expression.BitingLip:
                    Stamp(canvas, width, x + 12 * scale, y + (5 + dy) * scale, scale, 0x3C, stackalloc byte[] { 4, 4, 14, 14, 4 });
                    break;
                case Commentary.Expression.Dazzled:
                case Commentary.Expression.Surprised:
                case Commentary.Expression.Screaming:
                case Commentary.Expression.Stunned:
                    Stamp(canvas, width, x - 3, y + (1 + dy) * scale, scale, Accent, stackalloc byte[] { 4, 4, 31, 4, 4 });
                    break;
                case Commentary.Expression.Furious:
                    Stamp(canvas, width, x + 11 * scale, y + dy * scale, scale, 0x26, stackalloc byte[] { 10, 27, 0, 27, 10 });
                    break;
                case Commentary.Expression.Grinning:
                case Commentary.Expression.Delighted:
                case Commentary.Expression.Relieved:
                    Stamp(canvas, width, x + 15 * scale + 3, y + dy * scale, scale, 0x26, stackalloc byte[] { 10, 31, 31, 14, 4 });
                    break;
            }
        }

        private static void Stamp(Span<byte> canvas, int width, int x, int y, int scale, byte ink, ReadOnlySpan<byte> rows)
        {
            for (int r = 0; r < rows.Length * scale; r++)
                for (int i = 0; i < 5; i++)
                    if ((rows[r / scale] & (16 >> i)) != 0)
                        canvas.Slice((y + r) * width + x + scale * i, scale).Fill(ink);
        }

        private void Broadcast(Span<byte> canvas, int width, int left, int top, int size, bool compact)
        {
            int scale = compact ? 1 : 2;
            int right = left + size - 1;
            int centre = left + size / 2;
            var (line, offset) = _commentary.Current;
            byte[]? pixels = line?.Portrait(offset);
            bool painted = pixels != null;
            bool portrait = painted || _portraits.TryGetValue(_commentary.Face, out pixels);
            var scene = _commentary.Studio;
            if (!painted && portrait && (scene == Commentary.Scene.Tea || scene == Commentary.Scene.Jump || scene == Commentary.Scene.Bottle))
            {
                StudioScene(canvas, width, left, top, size, compact, pixels!);
                return;
            }
            if (portrait)
            {
                int px = compact ? centre - PortraitWidth / 2 : right - 4 - PortraitWidth * scale;
                int py = top + HeightFor(width) - (compact ? 4 : 3) - PortraitHeight * scale;
                for (int y = 0; y < PortraitHeight * scale; y++)
                {
                    var row = canvas.Slice((py + y) * width + px - 3, PortraitWidth * scale + 6);
                    row.Fill(Studio);
                    for (int x = 0; x < PortraitWidth * scale; x++)
                        row[x + 3] = pixels![(y / scale) * PortraitWidth + x / scale];
                }
                if (!painted) Accents(canvas, width, px, py, scale);
                if (!compact) centre = (left + px - 3) / 2;
            }

            // A live light and level bars frame the caption. Older packs keep the calls without a portrait.
            string live = _translate?.Invoke("hud.live") ?? "LIVE";
            if (live.Length > 9) live = live.Substring(0, 9);
            bool showCall = _commentary.Speaking || line?.First.Length > 0;
            if (ActorName != null)
                DrawName(canvas, width, centre, top + (compact ? 3 : 5), compact ? 7 : 11);
            else if (!compact)
            {
                int x = centre - live.Length * 4;
                int y = top + (showCall ? 6 : 17);
                Dot(canvas, width, x - 7, y + 2, 2, 2, 4, 0x16);
                Draw(canvas, width, x + 2, y, live, Accent);
            }
            if (showCall || compact)
            {
                string call = _translate?.Invoke(_commentary.Caption) ?? live;
                int cells = compact ? 8 : 11;
                int y = top + (compact && portrait ? (ActorName == null ? 15 : 21) : 26);
                CaptionLines(canvas, width, centre, y, call, cells);
            }
            // In 4:3 the bars flank the smaller portrait.
            int count = compact ? 4 : 9;
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < count; i++)
                {
                    int x = centre + side * ((compact ? 17 : 2) + i * (compact ? 3 : 4));
                    int y = top + (compact ? (portrait ? 40 : 45) : showCall ? 41 : 31);
                    int h = _commentary.Speaking ? (i * 3 + _commentary.Beat) % 5 : i % 2;
                    for (int dy = -h; dy <= h; dy++) canvas.Slice((y + dy) * width + x - 1, 2).Fill(MeterOn);
                }
        }
    }
}
