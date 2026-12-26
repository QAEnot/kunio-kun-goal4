using System;

namespace Kunio.Game.Net.Messages
{
    public enum InviteAction : byte { Issue, RevokeMine, Granted, Revoked, Denied }

    public sealed class InviteMessage : Message
    {
        public override MessageType Type => MessageType.Invite;
        public InviteAction Action { get; }
        public int Minutes { get; }
        public int Uses { get; }
        public bool Watch { get; }
        public string Credential { get; }

        public InviteMessage(InviteAction action, int minutes = 0, int uses = 0, bool watch = false, string credential = "")
        {
            if (action > InviteAction.Denied || minutes < 0 || minutes > 1440 || uses < 0 || uses > 64 ||
                (action == InviteAction.Issue ? minutes == 0 : minutes != 0 || uses != 0 || watch) ||
                (action == InviteAction.Granted ? !Client.RoomInvite.ValidCredential(credential) : credential != ""))
                throw new ArgumentException("Invalid invitation message");
            Action = action;
            Minutes = minutes;
            Uses = uses;
            Watch = watch;
            Credential = credential;
        }

        internal override void WriteBody(ref SpanWriter w)
        {
            w.U8((byte)Action);
            if (Action == InviteAction.Issue)
            {
                w.U16((ushort)Minutes);
                w.U8((byte)Uses);
                w.U8((byte)(Watch ? 1 : 0));
            }
            if (Action == InviteAction.Granted) w.Bytes(Wire.Utf8.GetBytes(Credential));
        }

        internal static InviteMessage ReadBody(ref SpanReader r)
        {
            var action = (InviteAction)r.U8();
            if (action == InviteAction.Granted) return new InviteMessage(action, credential: Wire.Utf8.GetString(r.Bytes(32)));
            if (action != InviteAction.Issue) return new InviteMessage(action);
            int minutes = r.U16(), uses = r.U8(), watch = r.U8();
            if (watch > 1) throw new FormatException("Invalid invitation role");
            return new InviteMessage(action, minutes, uses, watch == 1);
        }
    }
}
