using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// far $14 = <c>04:B204</c>, literal port: on-screen test and depth order of the sprite
    /// priority list $00A1 (count $F4, filled by 07:EB8C).
    /// <list type="bullet">
    /// <item><c>B26E</c>: clears the visibility flags $D9..$EB; $F5 = $10 when the camera copy
    /// Y high $F3 is non-zero. For every entry (object Y = entry &amp; $1F) the screen position
    /// relative to the camera copy $F0..$F3 is stored: X in $03AF+Y, Y (+$F5) in $03D5+Y,
    /// Y - Z in $03C2+Y. An entry with X outside 8..$FF is removed; otherwise the object becomes
    /// visible ($D9+Y = 1) when Y - Z is on the 256-line page. Entries flagged $20 are kept
    /// only while Y is on that page (else $03D5+Y = $FF and removed).</item>
    /// <item><c>B20D</c>: sort keys $C1+i = object Y - camera Y $EE, then a bubble sort of the
    /// list by descending key (swaps through $1F, pass flag $1C, limit $2B).</item>
    /// </list>
    /// The visibility flags are simulation state: player contact (06:B3AA), the surface
    /// lookups (06:977B, 06:A02A), the AI (03:B043), the markers (07:CC3C) and footprints
    /// (07:D7FA) read them. The screen positions and the list order are used only by the
    /// renderer (far $01, far $11).
    /// </summary>
    public static class ClassicSpriteVisibility
    {

        /// <summary>Far $14. The far-call wrapper's RAM effects are applied by the caller.</summary>
        public static void Update(Span<byte> ram) => Update(ram, ClassicViewRule.Classic);

        /// <summary>Far $14 under a view rule. <see cref="ClassicViewRule.Wide"/> (E11.g, not in the ROM): the
        /// horizontal test is "X inside <see cref="WideView"/>" instead of "screen X in 8..$FF"; everything else,
        /// including the 8-bit $03AF value and the vertical test, is the original's. <see cref="ClassicViewRule.Fill"/> (E19,
        /// not in the ROM): X inside <see cref="FillView"/>, and the vertical page reaches <see cref="FillView.Up"/> lines above
        /// the camera's top; the RAM bytes written are the original's.</summary>
        public static void Update(Span<byte> ram, ClassicViewRule rule)
        {
            ClassicRam.Validate(ram);
            Cull(ram, rule);
            Sort(ram);
        }

        // B26E
        private static void Cull(Span<byte> ram, ClassicViewRule rule)
        {
            var cpu = ClassicImage.From(ram);
            cpu.VisibilityFlags.Clear();
            cpu.SpriteOffsetY = cpu.Camera.ProjectionYHigh != 0 ? (byte)0x10 : (byte)0;
            if (cpu.SpriteCount == 0) return;
            int cameraX = cpu.Camera.ProjectionX;
            int up = rule == ClassicViewRule.Fill ? FillView.Up(cpu.Camera.ProjectionY) : 0;
            int x = 0;
            while (true)
            {
                int entry = cpu.SpriteList(x);
                var item = cpu.Slot(entry & 0x1F);
                bool remove;
                int objectX = item.X;
                // Visibility of slot 23 aliases projection X low. The ROM
                // reads the live projection again after every earlier entry.
                int screenX = (objectX - cpu.Camera.ProjectionX) & 0xFFFF;
                item.ScreenX = (byte)screenX;
                bool outside = rule switch
                {
                    ClassicViewRule.Wide => !WideView.Contains(cameraX, objectX),
                    ClassicViewRule.Fill => !FillView.Contains(cameraX, objectX),
                    _ => (screenX >> 8) != 0 || (screenX & 0xFF) < 0x08,
                };
                if (outside) remove = true;
                else
                {
                    int s = (item.Y + cpu.SpriteOffsetY) & 0xFFFF;
                    s = (s - cpu.Camera.ProjectionY) & 0xFFFF;
                    cpu.Scratch[0x2C] = (byte)s;
                    item.ScreenY = (byte)s;
                    cpu.Scratch[0x2D] = (byte)(s >> 8);
                    int raised = (s - item.Z) & 0xFFFF;
                    item.LiftedY = (byte)raised;
                    bool flagged;
                    // On the page: the high byte is 0 (16-bit 0..255); under Fill also up to `up` lines above it.
                    bool sOnPage = OnPage(s, up);
                    if (OnPage(raised, up))
                    {
                        if (cpu.Scratch[0x2D] != 0) item.ScreenY = 0xFF;                      // renderer byte, as the ROM
                        item.Visibility = 1;                                   // B2DF
                        flagged = (cpu.SpriteList(x) & 0x20) != 0;
                        if (!flagged) { remove = false; goto Next; }
                    }
                    // B2EB
                    flagged = (cpu.SpriteList(x) & 0x20) != 0;
                    if (!flagged) remove = true;
                    else if (sOnPage) remove = false;
                    else { item.ScreenY = 0xFF; remove = true; }
                }
            Next:
                if (remove)
                {
                    // B2FB: drop entry x, shifting the rest down (the copy runs at least once).
                    int k = x;
                    x = (x - 1) & 0xFF;
                    cpu.SpriteCount--;
                    do
                    {
                        cpu.SpriteList(k) = cpu.SpriteList(k + 1);
                        k = (k + 1) & 0xFF;
                    } while (k < cpu.SpriteCount);
                }
                x = (x + 1) & 0xFF;                                              // B30D
                if (x >= cpu.SpriteCount) return;
            }
        }

        private static bool OnPage(int value, int up)
        {
            int v = (short)value;
            return v >= -up && v < 0x100;
        }

        // B20D
        private static void Sort(Span<byte> ram)
        {
            var cpu = ClassicImage.From(ram);
            int x = 0;
            do
            {
                int y = cpu.SpriteList(x) & 0x1F;
                cpu.SpriteKey(x) = (byte)(cpu.Slot(y).YLow - cpu.Camera.ScrollYLow);
                x++;
            } while (x < cpu.SpriteCount);
            cpu.Scratch[0x2B] = cpu.SpriteCount;
            if (cpu.Scratch[0x2B] == 0) return;
            cpu.Scratch[0x2B]--;
            while (cpu.Scratch[0x2B] != 0)
            {
                cpu.Scratch[0x1C] = 0;
                for (x = 0; x < cpu.Scratch[0x2B]; x++)
                {
                    if (cpu.SpriteKey(x) >= cpu.SpriteKey(x + 1)) continue;
                    cpu.Scratch[0x1F] = cpu.SpriteList(x + 1);
                    cpu.SpriteList(x + 1) = cpu.SpriteList(x);
                    cpu.SpriteList(x) = cpu.Scratch[0x1F];
                    cpu.Scratch[0x1F] = cpu.SpriteKey(x + 1);
                    cpu.SpriteKey(x + 1) = cpu.SpriteKey(x);
                    cpu.SpriteKey(x) = cpu.Scratch[0x1F];
                    cpu.Scratch[0x1C]++;
                }
                if (cpu.Scratch[0x1C] == 0) return;
                cpu.Scratch[0x2B]--;
            }
        }
    }
}
