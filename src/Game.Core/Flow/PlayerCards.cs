using System;

namespace Kunio.Game.Core.Flow
{
    /// <summary>What a player card of the tactics screen shows (E14.h.2), as T358's 02/87 (research/notes/T358-LINEUP.md, 84 of 84 players
    /// confirmed): from the roster record of 01:BD18 that far $1F (01:BC12, <see cref="ClassicTeamStats"/>) loads.</summary>
    public readonly struct PlayerCard
    {
        public PlayerCard(int hp, int strength, int speed, int behaviour)
        {
            Hp = hp;
            Strength = strength;
            Speed = speed;
            Behaviour = behaviour;
        }

        /// <summary>Byte 0: HP (<c>$04E4</c>).</summary>
        public int Hp { get; }

        /// <summary>20 − 4 × (byte 2 &amp; 3): T358's number for the contact class (the original's table is 20, 15, 12, 8).</summary>
        public int Strength { get; }

        /// <summary>Byte 1 &amp; 3: the speed class 0-3, shown A-D (<c>$04D7</c>).</summary>
        public int Speed { get; }

        /// <summary>Byte 2 &gt;&gt; 6: the AI behaviour class 0-3, shown ? ♥ × ★ (<c>$04FD</c> bits 6-7).</summary>
        public int Behaviour { get; }

        public char SpeedLetter => (char)('A' + Speed);

        public string BehaviourIcon => Icons[Behaviour];

        private static readonly string[] Icons = { "?", "♥", "×", "★" };
    }

    public static class PlayerCards
    {
        /// <summary>The card of <paramref name="character"/> (0-5) of team <paramref name="team"/> (T358 id): 01:BD18[engine team] is the
        /// roster's address, 4 bytes a roster index (<see cref="Teams.FirstCharacter"/> + character).</summary>
        public static PlayerCard Read(ClassicPrgRom rom, int team, int character)
        {
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            if (character < 0 || character >= TeamLineup.Positions) throw new ArgumentOutOfRangeException(nameof(character));
            int engine = Teams.EngineTeam(team);
            int roster = rom.ReadWord(ClassicRomAddress.Source(1, (ushort)(0xBD18 + 2 * engine)));
            int record = roster + 4 * (Teams.FirstCharacter(team) + character);
            byte Byte(int i) => rom.ReadByte(ClassicRomAddress.Source(1, (ushort)(record + i)));
            return new PlayerCard(Byte(0), 20 - 4 * (Byte(2) & 3), Byte(1) & 3, Byte(2) >> 6);
        }
    }
}
