using System;
using Kunio.Game.Core.Flow;

namespace Kunio.Game.Net.Server.Admin
{
    /// <summary>What an operator's action does (docs/ADMIN.md §5).</summary>
    public enum AdminActionKind : byte
    {
        Kick = 1,
        SetHost = 2,
        SetCaptain = 3,
        ToList = 4,
        FreeSlot = 5,
        Settings = 6,
        ResetDraft = 7,
        ForceStart = 8,
        AbortMatch = 9,
        NextGame = 10,
        ReleasePause = 11,
        EndBreak = 12,
        Rename = 13,
        Lock = 14,
        MaxPlayers = 15,
    }

    /// <summary>
    /// An operator's action on the room, applied by <see cref="ServerCore.Admin"/> on the loop thread (E29.c): the operator has host
    /// authority without being a player in the room.
    /// </summary>
    public sealed class AdminAction
    {
        private AdminAction(AdminActionKind kind, int target, int side = -1, string reason = "", MatchConfig? settings = null)
        {
            Kind = kind;
            Target = target;
            Side = side;
            Reason = reason ?? "";
            Settings = settings;
        }

        public AdminActionKind Kind { get; }

        /// <summary>The player id, or the human number for <see cref="AdminActionKind.FreeSlot"/>.</summary>
        public int Target { get; }

        /// <summary>For <see cref="AdminActionKind.SetCaptain"/> of a list player in the Room: the side (0/1) whose captain it replaces.</summary>
        public int Side { get; }

        /// <summary>The operator's reason for a kick (only in the log); the new name for <see cref="AdminActionKind.Rename"/>.</summary>
        public string Reason { get; }

        /// <summary>For <see cref="AdminActionKind.Settings"/>: the config whose settings the room takes (its teams, humans and line-ups
        /// are ignored; <see cref="MatchConfig"/> checked the ranges).</summary>
        public MatchConfig? Settings { get; }

        public static AdminAction Kick(int playerId, string reason = "") => new AdminAction(AdminActionKind.Kick, playerId, reason: reason);
        public static AdminAction SetHost(int playerId) => new AdminAction(AdminActionKind.SetHost, playerId);
        public static AdminAction SetCaptain(int playerId, int side = -1) => new AdminAction(AdminActionKind.SetCaptain, playerId, side);
        public static AdminAction ToList(int playerId) => new AdminAction(AdminActionKind.ToList, playerId);
        public static AdminAction FreeSlot(int number) => new AdminAction(AdminActionKind.FreeSlot, number);

        public static AdminAction ChangeSettings(MatchConfig settings) =>
            new AdminAction(AdminActionKind.Settings, 0, settings: settings ?? throw new ArgumentNullException(nameof(settings)));

        public static AdminAction ResetDraft() => new AdminAction(AdminActionKind.ResetDraft, 0);
        public static AdminAction ForceStart() => new AdminAction(AdminActionKind.ForceStart, 0);
        public static AdminAction AbortMatch() => new AdminAction(AdminActionKind.AbortMatch, 0);

        /// <summary>From the result: the next game, or a new series.</summary>
        public static AdminAction NextGame(bool newSeries) => new AdminAction(AdminActionKind.NextGame, newSeries ? 1 : 0);

        public static AdminAction ReleasePause() => new AdminAction(AdminActionKind.ReleasePause, 0);

        /// <summary>Ends a held break now, even while a team waits for its absent humans.</summary>
        public static AdminAction EndBreak() => new AdminAction(AdminActionKind.EndBreak, 0);

        public static AdminAction Rename(string name) => new AdminAction(AdminActionKind.Rename, 0, reason: name);

        /// <summary>A locked room refuses new players; a dropped player with a kept slot may still come back.</summary>
        public static AdminAction Lock(bool locked) => new AdminAction(AdminActionKind.Lock, locked ? 1 : 0);

        /// <summary>New handshakes get player ids 1..<paramref name="max"/> (1-32); players above it stay.</summary>
        public static AdminAction MaxPlayers(int max) => new AdminAction(AdminActionKind.MaxPlayers, max);

        public override string ToString() => Kind switch
        {
            AdminActionKind.FreeSlot => $"free slot of human {Target}",
            AdminActionKind.SetCaptain when Side >= 0 => $"captain {Target} side {Side}",
            AdminActionKind.Kick => $"kick {Target}" + (Reason.Length > 0 ? $" ({Reason})" : ""),
            AdminActionKind.SetHost => $"host {Target}",
            AdminActionKind.SetCaptain => $"captain {Target}",
            AdminActionKind.ToList => $"to the list {Target}",
            AdminActionKind.Settings => "settings",
            AdminActionKind.ResetDraft => "reset the draft",
            AdminActionKind.ForceStart => "force start",
            AdminActionKind.AbortMatch => "abort the match",
            AdminActionKind.NextGame => Target == 1 ? "new series" : "next game",
            AdminActionKind.ReleasePause => "release the pause",
            AdminActionKind.EndBreak => "end the break",
            AdminActionKind.Rename => $"rename the room '{Reason}'",
            AdminActionKind.Lock => Target == 1 ? "lock the room" : "unlock the room",
            AdminActionKind.MaxPlayers => $"max players {Target}",
            _ => Kind.ToString(),
        };
    }
}
