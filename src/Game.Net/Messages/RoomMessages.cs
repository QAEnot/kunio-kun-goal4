using System;

namespace Kunio.Game.Net.Messages
{
    /// <summary>One plain-text line. Only the server supplies the sender name.</summary>
    public sealed class RoomChat : Message
    {
        public const int MaxCharacters = 160;
        public override MessageType Type => MessageType.RoomChat;
        public string Sender { get; }
        public string Text { get; }

        public RoomChat(string text, string sender = "")
        {
            Sender = Wire.CheckString(sender, nameof(sender));
            if (string.IsNullOrWhiteSpace(text) || text.Length > MaxCharacters || !SingleLine(text) || !SingleLine(sender))
                throw new ArgumentException("Expected a single chat line.", nameof(text));
            Wire.Utf8.GetByteCount(text);
            Text = text;
        }

        public static bool SingleLine(string value)
        {
            foreach (char c in value)
                if (char.IsControl(c) || c == '\u2028' || c == '\u2029' || c >= '\u202a' && c <= '\u202e'
                    || c >= '\u2066' && c <= '\u2069') return false;
            return true;
        }

        internal override void WriteBody(ref SpanWriter w)
        {
            w.String(Sender);
            byte[] line = Wire.Utf8.GetBytes(Text);
            w.U16((ushort)line.Length);
            w.Bytes(line);
        }

        internal static RoomChat ReadBody(ref SpanReader r)
        {
            string sender = r.String();
            int size = r.U16();
            if (size > 3 * MaxCharacters) throw new FormatException("Chat line too long.");
            return new RoomChat(Wire.Utf8.GetString(r.Bytes(size)), sender);
        }
    }

    public enum LockerPage : byte { Menu, Tactics, Kit, Music }

    /// <summary>Ephemeral UI state, scoped to a captain's teammates. Never interpreted as an edit or a match command.</summary>
    public sealed class LockerPreview : Message
    {
        private readonly byte[] _state;
        public override MessageType Type => MessageType.LockerPreview;
        public LockerPage Page { get; }
        public ReadOnlySpan<byte> State => _state;

        public LockerPreview(LockerPage page, ReadOnlySpan<byte> state)
        {
            int length = page switch
            {
                LockerPage.Menu => 2,
                LockerPage.Tactics => 20,
                LockerPage.Kit => 3,
                LockerPage.Music => 4,
                _ => throw new ArgumentOutOfRangeException(nameof(page)),
            };
            if (state.Length != length) throw new ArgumentException("Invalid locker preview length.", nameof(state));
            Page = page;
            _state = state.ToArray();
        }

        internal override void WriteBody(ref SpanWriter w)
        {
            w.U8((byte)Page);
            w.Bytes(State);
        }

        internal static LockerPreview ReadBody(ref SpanReader r) => new LockerPreview((LockerPage)r.U8(), r.Bytes(r.Rest.Length));
    }
}
