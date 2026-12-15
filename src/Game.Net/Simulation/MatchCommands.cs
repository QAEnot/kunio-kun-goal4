using System;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Messages;

namespace Kunio.Game.Net.Simulation
{
    /// <summary>
    /// The argument bytes of the §8 commands (E5.f; NETPLAY.md §8 "Arguments"). Sides are engine sides (0 left, 1 right: the
    /// <c>MatchConfig.HostTeam</c> plays on the left).
    /// <list type="bullet">
    /// <item>1 ReleasePause: none.</item>
    /// <item>2 EndBreak: for engine side 0 then 1: B formation, 6 B characters (the captains' half settings,
    /// <c>MatchRules.WriteLineup</c>): 14 bytes.</item>
    /// <item>3 SetController: B side, B position (0-5), B human number (0 = the AI, 1-12).</item>
    /// <item>4 SwapPositions: B side, B position a, B position b.</item>
    /// <item>5 BreakVote (request only, E5.q): B 1 wait / 0 go on.</item>
    /// <item>6 Music (server only, E25.s): B tune 1-127, written to <c>$055A</c> (the next kickoff plays it).</item>
    /// </list>
    /// </summary>
    public static class MatchCommands
    {
        public const int EndBreakSize = 2 * (1 + TeamLineup.Positions);

        public static Command ReleasePause() => new Command(CommandId.ReleasePause, ReadOnlySpan<byte>.Empty);

        /// <summary>EndBreak with the line-ups of the config teams on each engine side.</summary>
        public static Command EndBreak(MatchConfig config)
        {
            if (config is null) throw new ArgumentNullException(nameof(config));
            var args = new byte[EndBreakSize];
            for (int side = 0; side < 2; side++)
            {
                TeamLineup lineup = config.Lineup(side ^ config.HostTeam);
                args[side * 7] = (byte)lineup.Formation;
                lineup.Characters.CopyTo(args.AsSpan(side * 7 + 1, TeamLineup.Positions));
            }

            return new Command(CommandId.EndBreak, args);
        }

        public static Command SetController(int side, int position, int human)
        {
            if ((uint)side > 1) throw new ArgumentOutOfRangeException(nameof(side));
            if ((uint)position >= TeamLineup.Positions) throw new ArgumentOutOfRangeException(nameof(position));
            if ((uint)human > 12) throw new ArgumentOutOfRangeException(nameof(human));
            return new Command(CommandId.SetController, new[] { (byte)side, (byte)position, (byte)human });
        }

        /// <summary>E25.s: the highest tune id a captain may choose (T358's list ends at $56).</summary>
        public const byte MaxTune = 0x7F;

        public static Command Music(byte tune) => new Command(CommandId.Music, new[] { tune });

        public static Command BreakVote(bool wait) => new Command(CommandId.BreakVote, new[] { wait ? (byte)1 : (byte)0 });

        public static Command SwapPositions(int side, int a, int b)
        {
            if ((uint)side > 1) throw new ArgumentOutOfRangeException(nameof(side));
            if ((uint)a >= TeamLineup.Positions || (uint)b >= TeamLineup.Positions) throw new ArgumentOutOfRangeException(nameof(a));
            return new Command(CommandId.SwapPositions, new[] { (byte)side, (byte)a, (byte)b });
        }

        /// <summary>Empty when the arguments have the command's layout and range, else why not (the match state is not checked).</summary>
        public static string CheckArgs(Command command)
        {
            if (command is null) throw new ArgumentNullException(nameof(command));
            ReadOnlySpan<byte> a = command.Args;
            switch (command.Id)
            {
                case CommandId.ReleasePause:
                    return a.Length == 0 ? "" : "no arguments";
                case CommandId.EndBreak:
                    if (a.Length != EndBreakSize) return "two line-ups of 7 bytes";
                    for (int side = 0; side < 2; side++)
                    {
                        if (a[side * 7] > (byte)Formation.F221) return "formation";
                        int seen = 0;
                        for (int i = 0; i < TeamLineup.Positions; i++)
                        {
                            byte c = a[side * 7 + 1 + i];
                            if (c >= TeamLineup.Positions || (seen >> c & 1) != 0) return "characters";
                            seen |= 1 << c;
                        }
                    }

                    return "";
                case CommandId.SetController:
                    return a.Length == 3 && a[0] <= 1 && a[1] < TeamLineup.Positions && a[2] <= 12 ? "" : "side, position, human";
                case CommandId.SwapPositions:
                    return a.Length == 3 && a[0] <= 1 && a[1] < TeamLineup.Positions && a[2] < TeamLineup.Positions ? "" : "side, a, b";
                case CommandId.BreakVote:
                    return a.Length == 1 && a[0] <= 1 ? "" : "1 wait / 0 go on";
                case CommandId.Music:
                    return a.Length == 1 && a[0] >= 1 && a[0] <= MaxTune ? "" : "a tune 1-127";
                default:
                    return "unknown command";
            }
        }
    }
}
