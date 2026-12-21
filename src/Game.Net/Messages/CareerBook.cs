using System;
using System.Collections.Generic;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;

namespace Kunio.Game.Net.Messages
{
    // Bounded, portable campaign. Reconstruct results using the same rules as the server.
    // Saves are user content. They cannot change a running match or directly assign points.
    public sealed class CareerBook
    {
        public const int Limit = 6400;
        public Guid Id { get; private set; } = Guid.NewGuid();
        public uint Created { get; private set; } = (uint)DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        public uint Revision { get; internal set; }
        public ClassicCareer Season { get; private set; }
        public int Opponent { get; internal set; }
        internal readonly List<Appearance[]> Players = new List<Appearance[]>();
        public IReadOnlyList<Appearance> Game(int index) => Players[index];

        internal CareerBook(ClassicPrgRom rom) => Season = new ClassicCareer(rom);

        internal byte[] Encode()
        {
            var b = new byte[Limit];
            var w = new SpanWriter(b);
            w.U8(2);
            w.Bytes(Id.ToByteArray());
            w.U32(Created);
            w.U32(Revision);
            w.U8((byte)Opponent);
            CareerSave save = Season.Save();
            w.U8(save.Formation);
            w.U8(save.Plan!.Value);
            w.U16(save.Seed);
            w.Bytes(save.Order);
            w.Bytes(save.Mood);
            w.U8((byte)Season.Count);
            for (int i = 0; i < Season.Count; i++)
            {
                CareerGame game = Season.Game(i);
                w.U8((byte)game.Opponent);
                w.U8((byte)game.Goals);
                w.U8((byte)game.Against);
                w.U8(game.Frame);
                foreach (Appearance player in Players[i])
                {
                    w.String(player.Name);
                    w.U8(player.Goals);
                    w.U8(player.Shots);
                    w.U8(player.Assists);
                }
            }
            return b.AsSpan(0, w.Position).ToArray();
        }

        public static CareerBook Decode(ClassicPrgRom rom, ReadOnlySpan<byte> bytes)
        {
            if (bytes.Length > Limit) throw new FormatException("Oversized season.");
            var r = new SpanReader(bytes);
            if (r.U8() != 2) throw new FormatException("Unknown season version.");
            var book = new CareerBook(rom)
            {
                Id = new Guid(r.Bytes(16)), Created = r.U32(), Revision = r.U32(), Opponent = r.U8()
            };
            byte shape = r.U8(), plan = r.U8();
            ushort seed = r.U16();
            byte[] order = r.Bytes(12).ToArray(), mood = r.Bytes(12).ToArray();
            int count = r.U8();
            if (count > 40 || book.Id == Guid.Empty || book.Revision < count ||
                book.Opponent >= ClassicCareer.TeamsCount) throw new FormatException("Invalid season.");
            for (int i = 0; i < count; i++)
            {
                book.Record(r.U8(), r.U8(), r.U8(), r.U8());
                var players = new Appearance[6];
                for (int p = 0; p < players.Length; p++)
                {
                    string name = r.String();
                    if (Wire.Utf8.GetByteCount(name) > Appearance.NameBytes || Array.Exists(name.ToCharArray(), char.IsControl))
                        throw new FormatException("Invalid participant.");
                    players[p] = new Appearance(name, r.U8(), r.U8(), r.U8());
                }
                book.Players.Add(players);
            }
            r.End();
            var standings = book.Season;
            if (standings.End == CareerEnd.None && !standings.Available(book.Opponent))
                throw new FormatException("Unavailable opponent.");
            book.Season = ClassicCareer.Load(rom, new CareerSave(4, standings.Save().Games, standings.Cup,
                order, mood, seed, shape, plan));
            return book;
        }

        internal void Record(int opponent, int goals, int against, byte frame)
        {
            Season.RecordResult(opponent, goals, against, frame);
            if (!Season.Cup && Season.Qualified) Season.JoinCup();
        }
    }

    public readonly struct Appearance
    {
        internal const int NameBytes = 20;
        public string Name { get; }
        public byte Goals { get; }
        public byte Shots { get; }
        public byte Assists { get; }
        internal Appearance(string name, int goals = 0, int shots = 0, int assists = 0)
        {
            if (Array.Exists(name.ToCharArray(), char.IsControl)) name = "";
            while (Wire.Utf8.GetByteCount(name) > NameBytes)
                name = name.Substring(0, name.Length - (char.IsLowSurrogate(name[name.Length - 1]) ? 2 : 1));
            Name = name;
            Goals = (byte)Math.Min(255, goals);
            Shots = (byte)Math.Min(255, shots);
            Assists = (byte)Math.Min(255, assists);
        }
    }

    public sealed class CareerEvent
    {
        public CareerEvent(byte actor, string name, CareerAction action, byte a, byte b, byte question = 0, byte reply = 0)
        {
            Actor = actor;
            Name = name;
            Action = action;
            A = a;
            B = b;
            Question = question;
            Reply = reply;
        }
        public byte Actor { get; }
        public string Name { get; }
        public CareerAction Action { get; }
        public byte A { get; }
        public byte B { get; }
        public byte Question { get; }
        public byte Reply { get; }
    }
}
