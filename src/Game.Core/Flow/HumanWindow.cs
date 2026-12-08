using System;

namespace Kunio.Game.Core.Flow
{
    /// <summary>
    /// E6.c: the pad window (research/notes/TWELVE_PLAYERS.md §3.2). The RAM has four pad slots; a match with <see cref="HumanControl"/>
    /// keeps every human's pad record outside it and lends a slot to one human at a time around the literal ports
    /// (<see cref="ClassicPadRouter"/>, <see cref="ClassicKickoffInput"/>), which stay unchanged.
    /// <list type="bullet">
    /// <item>Resident slots: slot t (0/1) holds the record of side t's captain (<see cref="HumanControl.Captain"/>; with none, or one
    /// without an object of the side: the side's lowest-numbered human with an object); slot 2+t holds the record of the side's
    /// lowest-numbered other human with an object (none: the slot keeps what the poll gave it). Team requests (`$0570+team`) and the
    /// AI's leader (`$0568+team`, which <see cref="HumanSetup"/> keeps on the captain's object) so read the captain.</item>
    /// <item>Open play: humans in ascending number; the captain in its team's slot, the others in slot 2+team; the slot's hold, press and
    /// 7 gesture bytes and `$0568+slot` are swapped in, the router runs, they are swapped back; then the resident records go in.</item>
    /// <item>Kickoff (`$5C` bit 0): the ball owner's human alone, in slot owner &amp; 1 (the by-pad write of 04:B850 lands on `$0479+slot`;
    /// at a kickoff the owner is object 0 or 1).</item>
    /// <item>Shootout (`$57` bit 5, E6.f): a slot's resident is the human of its object (<see cref="Penalties"/> puts the kicker and
    /// keeper there; a goalkeeper without its own human: <see cref="Penalties.KeeperHuman"/>, E13.i); the original's routing runs on the
    /// four slots, the other humans rest.</item>
    /// </list>
    /// </summary>
    public static class HumanWindow
    {
        private const int Assignment = 0x568, Hold = 0x04, Press = 0x08;
        private static readonly int[] Gestures = { 0x56C, 0x570, 0x574, 0x578, 0x57C, 0x580, 0x584 };

        /// <summary>07:EDCD's edge rule per human: press = raw &amp; ~previous hold, hold = raw. <paramref name="pads"/> are the 12 raw
        /// bytes by human number (index 0 = human 1).</summary>
        public static void Poll(HumanControl humans, ReadOnlySpan<byte> pads)
        {
            if (humans is null) throw new ArgumentNullException(nameof(humans));
            if (pads.Length != HumanControl.Humans) throw new ArgumentException("Twelve pad bytes are required.", nameof(pads));
            for (int h = 1; h <= HumanControl.Humans; h++)
            {
                Span<byte> record = humans.Record(h);
                byte raw = pads[h - 1];
                record[1] = (byte)((raw ^ record[0]) & raw);
                record[0] = raw;
            }
        }

        /// <summary>The raw bytes for the four RAM slots (<see cref="ClassicPadPoll.Poll"/>): each slot's resident human's, 0 for none.</summary>
        public static void SlotPads(ReadOnlySpan<byte> ram, HumanControl humans, ReadOnlySpan<byte> pads, Span<byte> slots)
        {
            for (int slot = 0; slot < ClassicPadPoll.PadCount; slot++)
            {
                int h = Resident(ram, humans, slot);
                slots[slot] = h == 0 ? (byte)0 : pads[h - 1];
            }
        }

        /// <summary>The human whose record a RAM slot holds between routings (0: none).</summary>
        public static int Resident(ReadOnlySpan<byte> ram, HumanControl humans, int slot)
        {
            if (Shootout(ram))
            {
                byte assigned = ram[Assignment + slot];
                if (assigned > HumanControl.LastObject) return 0;
                int owner = humans.HumanOf(assigned);
                // E13.i: the defending goalkeeper without its own human is driven by the side's keeper human.
                return owner == 0 && assigned >= 0x0A ? Penalties.KeeperHuman(humans, assigned & 1) : owner;
            }

            int team = slot & 1;
            int captain = Captain(humans, team);
            if (slot < 2) return captain;
            for (int h = 1; h <= HumanControl.Humans; h++)
                if (h != captain && OnSide(humans, h, team)) return h;
            return 0;
        }

        private static bool OnSide(HumanControl humans, int h, int side) => humans.Object(h) != HumanControl.None && (humans.Object(h) & 1) == side;

        /// <summary>After the poll: the residents' gesture bytes from the RAM into their records (code outside the router, such as the
        /// score screen's input 04:B8B0, updates the slots' gestures in place), then each slot's resident record into the RAM.</summary>
        public static void Settle(Span<byte> ram, HumanControl humans)
        {
            Sync(ram, humans);
            Put(ram, humans);
        }

        // The residents' gesture bytes (RAM) into their records.
        internal static void Sync(ReadOnlySpan<byte> ram, HumanControl humans)
        {
            for (int slot = 0; slot < ClassicPadPoll.PadCount; slot++)
            {
                int h = Resident(ram, humans, slot);
                if (h == 0) continue;
                Span<byte> record = humans.Record(h);
                for (int i = 0; i < Gestures.Length; i++) record[2 + i] = ram[Gestures[i] + slot];
            }
        }

        // Each slot's resident record (hold, press, gestures) into the RAM.
        internal static void Put(Span<byte> ram, HumanControl humans)
        {
            for (int slot = 0; slot < ClassicPadPoll.PadCount; slot++)
            {
                int h = Resident(ram, humans, slot);
                if (h != 0) Put(ram, humans.Record(h), slot);
            }
        }

        /// <summary>05:BD9F (kickoff setup) clears the gesture bytes of the four slots: every human's go.</summary>
        public static void ClearGestures(HumanControl humans)
        {
            for (int h = 1; h <= HumanControl.Humans; h++) humans.Record(h).Slice(2, Gestures.Length).Clear();
        }

        /// <summary>04:B4B2..B4C8 for a match with humans: the kickoff input or the router, through the window.</summary>
        public static void Route(Span<byte> ram, HumanControl humans, ClassicPrgRom rom)
        {
            if (humans is null) throw new ArgumentNullException(nameof(humans));
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            ClassicRam.Validate(ram);
            if (Shootout(ram)) Series(ram, humans, rom);
            else if ((ram[0x5C] & 1) != 0) Kickoff(ram, humans, rom);
            else Open(ram, humans, rom);
        }

        // `$57` bit 5: a penalty series.
        private static bool Shootout(ReadOnlySpan<byte> ram) => (ram[0x57] & 0x20) != 0;

        // E6.f: in a shootout the slots are the kick's (Penalties.Setup): the residents are the humans of the slots' objects, the
        // original's routing runs on them as on four pads, and the other humans rest.
        private static void Series(Span<byte> ram, HumanControl humans, ClassicPrgRom rom)
        {
            Settle(ram, humans);
            if ((ram[0x5C] & 1) != 0) ClassicKickoffInput.Route(ram, rom);
            else for (int pad = 0; pad < ClassicPadPoll.PadCount; pad++) ClassicPadRouter.Route(ram, pad, rom);
            for (int slot = 0; slot < ClassicPadPoll.PadCount; slot++)
            {
                int h = Resident(ram, humans, slot);
                if (h != 0) Take(ram, slot, humans.Record(h));
            }
        }

        private static void Open(Span<byte> ram, HumanControl humans, ClassicPrgRom rom)
        {
            Span<byte> saved = stackalloc byte[HumanControl.RecordSize];
            Sync(ram, humans);
            for (int h = 1; h <= HumanControl.Humans; h++)
            {
                byte obj = humans.Object(h);
                if (obj == HumanControl.None) continue;
                int team = obj & 1;
                int slot = Captain(humans, team) == h ? team : 2 + team;
                byte assigned = ram[Assignment + slot];
                Take(ram, slot, saved);
                Put(ram, humans.Record(h), slot);
                ram[Assignment + slot] = obj;
                ClassicPadRouter.Route(ram, slot, rom);
                Take(ram, slot, humans.Record(h));
                Put(ram, saved, slot);
                ram[Assignment + slot] = assigned;
            }

            Put(ram, humans);
        }

        private static void Kickoff(Span<byte> ram, HumanControl humans, ClassicPrgRom rom)
        {
            Span<byte> assigned = stackalloc byte[ClassicPadPoll.PadCount];
            ram.Slice(Assignment, ClassicPadPoll.PadCount).CopyTo(assigned);
            int owner = ram[0x4D6];
            int h = owner <= HumanControl.LastObject ? humans.HumanOf(owner) : 0;
            int slot = owner & 1;
            byte hold = ram[Hold + slot], press = ram[Press + slot];
            ram.Slice(Assignment, ClassicPadPoll.PadCount).Fill(0xFF);
            if (h != 0)
            {
                ram[Hold + slot] = humans.Record(h)[0];
                ram[Press + slot] = humans.Record(h)[1];
                ram[Assignment + slot] = (byte)owner;
            }

            ClassicKickoffInput.Route(ram, rom);
            ram[Hold + slot] = hold;
            ram[Press + slot] = press;
            assigned.CopyTo(ram.Slice(Assignment));
        }

        // The side's captain; with none, or one without an object of the side, the side's lowest-numbered human with an object.
        internal static int Captain(HumanControl humans, int team)
        {
            int h = humans.Captain(team);
            if (h != 0 && OnSide(humans, h, team)) return h;
            for (h = 1; h <= HumanControl.Humans; h++)
                if (OnSide(humans, h, team)) return h;
            return 0;
        }

        // The slot's bytes into a record (the press counter is not a RAM byte and is kept).
        private static void Take(ReadOnlySpan<byte> ram, int slot, Span<byte> record)
        {
            record[0] = ram[Hold + slot];
            record[1] = ram[Press + slot];
            for (int i = 0; i < Gestures.Length; i++) record[2 + i] = ram[Gestures[i] + slot];
        }

        private static void Put(Span<byte> ram, ReadOnlySpan<byte> record, int slot)
        {
            ram[Hold + slot] = record[0];
            ram[Press + slot] = record[1];
            for (int i = 0; i < Gestures.Length; i++) ram[Gestures[i] + slot] = record[2 + i];
        }
    }
}
