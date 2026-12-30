using System;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;

namespace Kunio.Game.Presentation.Modern
{
    /// <summary>Capture the editable backgrounds on a private kickoff and break. Keep palette slots
    /// so subsequent brush strokes need no more simulation or changes to the game's PPU.</summary>
    public sealed class StadiumPreview
    {
        private readonly byte[] _slots = new byte[StadiumSkin.PitchSize], _palette = new byte[16];
        private readonly byte[] _stands = new byte[StadiumSkin.StandSize];

        private readonly int[] _layout = new int[64 * 30];
        private readonly byte[] _atlas = new byte[StadiumSkin.AtlasWidth * StadiumSkin.AtlasHeight];
        public ReadOnlySpan<byte> OriginalStands => _stands;
        public ReadOnlySpan<byte> Atlas => _atlas;
        public int TileAt(int x, int y) => _layout[(y >> 3) * 64 + (x >> 3)] + (y & 7) * StadiumSkin.AtlasWidth + (x & 7);

        public StadiumPreview(ClassicPrgRom rom, byte[] chr, StadiumArt? art, FieldSurface surface)
        {
            var config = new MatchConfig(1, 0, surface: surface);
            var ram = MatchStarter.Start(config, rom, 0x2468).Ram.ToArray();
            var presentation = new ClassicPresentation(chr) { Field = new FieldLayer(), Stadium = art };
            presentation.InterruptsFromState(ram);
            presentation.StepState.Rules = new MatchRules(config);
            var pads = new byte[4];
            bool pitch = false, stands = false;
            presentation.FieldRendered = (field, state) =>
            {
                if (pitch || state.Palette[13] != 0x30) return;
                pitch = true;
                Array.Copy(state.Palette, _palette, 16);
                for (byte i = 0; i < 16; i++) state.Palette[i] = i;
                // ClassicBackgroundBank (07:DE0B) switches R1 at camera X $200.
                byte bank = state.ChrBanks[1];
                var half = new byte[_slots.Length / 2];
                const int width = FieldLayer.Width / 2;
                for (int x = 0; x < FieldLayer.Width; x += width)
                {
                    state.ChrBanks[1] = (byte)(new ClassicMatchState(ram).GroundBank + (x == 0 ? 4 : 2));
                    field.Render(state, x, 0, width, FieldLayer.Height, half);
                    for (int y = 0; y < FieldLayer.Height; y++)
                        Array.Copy(half, y * width, _slots, y * FieldLayer.Width + x, width);
                }
                state.ChrBanks[1] = bank;
                Array.Copy(_palette, state.Palette, 16);
            };
            for (int step = 0; step < 80 && !stands; step++)
            {
                if (step == 18) new ClassicMatchEditor(ram).SetSubscreen(7); // ClassicMatchFlow half-time entry
                presentation.Step(ram, rom, pads, _ =>
                {
                    // The first stadium frame can still carry the previous pitch palette.
                    if (stands || !presentation.StadiumRendered || presentation.State.Palette[0] != 0x0F ||
                        presentation.State.Palette[1] != 0x30) return;
                    StadiumArt.RenderWide(presentation.State, art, 0, 0, _stands, StadiumSkin.StandWidth,
                        0, 0, StadiumSkin.StandWidth, StadiumSkin.StandHeight, 0, 0);
                    for (int i = 0; i < _layout.Length; i++)
                        StadiumArt.Sample(presentation.State, art, (i % 64) * 8, (i / 64) * 8, out _layout[i]);
                    for (int i = 0; i < _atlas.Length; i++)
                    {
                        int x = i % StadiumSkin.AtlasWidth, y = i / StadiumSkin.AtlasWidth;
                        _atlas[i] = StadiumArt.TileColour(presentation.State, art, (y >> 3) * 16 + (x >> 3 & 15), x >> 7, x, y);
                    }
                    stands = true;
                });
            }
            if (!pitch || !stands) throw new InvalidOperationException("Stadium preview unavailable");
        }

        public void Render(StadiumSkin skin, bool stands, Span<byte> pixels)
        {
            if (stands)
            {
                for (int i = 0; i < _stands.Length; i++)
                    pixels[i] = skin.StandPixel(i % StadiumSkin.StandWidth, i / StadiumSkin.StandWidth, _stands[i], 0x30,
                        TileAt(i % StadiumSkin.StandWidth, i / StadiumSkin.StandWidth));
                return;
            }
            for (int i = 0; i < _slots.Length; i++)
                pixels[i] = skin.FieldPixel(i % FieldLayer.Width, i / FieldLayer.Width, _slots[i],
                    _palette[_slots[i]], _palette[13], _palette[0], _palette[3]);
        }
    }
}
