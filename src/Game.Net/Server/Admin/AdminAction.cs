using System;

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
    }

    /// <summary>
    /// An operator's action on the room, applied by <see cref="ServerCore.Admin"/> on the loop thread (E29.c): the operator has host
    /// authority without being a player in the room.
    /// </summary>
    public sealed class AdminAction
    {
        private AdminAction(AdminActionKind kind, int target, int side = -1, string reason = "")
        {
            Kind = kind;
            Target = target;
            Side = side;
            Reason = reason ?? "";
        }

        public AdminActionKind Kind { get; }

        /// <summary>The player id, or the human number for <see cref="AdminActionKind.FreeSlot"/>.</summary>
        public int Target { get; }

        /// <summary>For <see cref="AdminActionKind.SetCaptain"/> of a list player in the Room: the side (0/1) whose captain it replaces.</summary>
        public int Side { get; }

        /// <summary>The operator's reason for a kick (only in the log).</summary>
        public string Reason { get; }

        public static AdminAction Kick(int playerId, string reason = "") => new AdminAction(AdminActionKind.Kick, playerId, reason: reason);
        public static AdminAction SetHost(int playerId) => new AdminAction(AdminActionKind.SetHost, playerId);
        public static AdminAction SetCaptain(int playerId, int side = -1) => new AdminAction(AdminActionKind.SetCaptain, playerId, side);
        public static AdminAction ToList(int playerId) => new AdminAction(AdminActionKind.ToList, playerId);
        public static AdminAction FreeSlot(int number) => new AdminAction(AdminActionKind.FreeSlot, number);

        public override string ToString() => Kind switch
        {
            AdminActionKind.FreeSlot => $"free slot of human {Target}",
            AdminActionKind.SetCaptain when Side >= 0 => $"captain {Target} side {Side}",
            AdminActionKind.Kick => $"kick {Target}" + (Reason.Length > 0 ? $" ({Reason})" : ""),
            AdminActionKind.SetHost => $"host {Target}",
            AdminActionKind.SetCaptain => $"captain {Target}",
            _ => $"to the list {Target}",
        };
    }
}
