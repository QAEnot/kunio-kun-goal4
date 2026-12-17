using System;
using System.Collections.Generic;

namespace Kunio.Game.Net.Messages
{
    /// <summary>
    /// E30.b (protocol 8, docs/UPDATES.md §2): the extension tail that ends every frozen message: <c>(B field id, U16 length,
    /// bytes)*</c> up to the end of the message, ids 1..255 ascending and unique. A later protocol adds information as new ids, never
    /// by changing a frozen message's prefix, so any client of protocol 8 or later can still read the prefix. A message's own known
    /// ids are parsed into its typed fields (a wrong length is malformed); the other ids are kept here, so a message round-trips.
    /// </summary>
    public sealed class MessageTail
    {
        public static readonly MessageTail Empty = new MessageTail(Array.Empty<KeyValuePair<byte, byte[]>>());

        private readonly KeyValuePair<byte, byte[]>[] _fields;

        /// <summary>The fields in any order; ids 1..255, unique, each at most <see cref="ushort.MaxValue"/> bytes.</summary>
        public MessageTail(IEnumerable<KeyValuePair<byte, byte[]>> fields)
        {
            if (fields is null) throw new ArgumentNullException(nameof(fields));
            var list = new List<KeyValuePair<byte, byte[]>>();
            foreach (KeyValuePair<byte, byte[]> f in fields)
            {
                if (f.Key == 0) throw new ArgumentException("Field id 0 is reserved.", nameof(fields));
                if (f.Value is null) throw new ArgumentNullException(nameof(fields));
                if (f.Value.Length > ushort.MaxValue) throw new ArgumentException("A field is at most 65535 bytes.", nameof(fields));
                list.Add(new KeyValuePair<byte, byte[]>(f.Key, (byte[])f.Value.Clone()));
            }

            list.Sort((a, b) => a.Key.CompareTo(b.Key));
            for (int i = 1; i < list.Count; i++)
                if (list[i].Key == list[i - 1].Key) throw new ArgumentException($"Field id {list[i].Key} twice.", nameof(fields));
            _fields = list.ToArray();
        }

        public int Count => _fields.Length;

        /// <summary>The ids, ascending.</summary>
        public IEnumerable<byte> Ids
        {
            get { foreach (KeyValuePair<byte, byte[]> f in _fields) yield return f.Key; }
        }

        public bool Has(byte id) => Find(id) >= 0;

        /// <summary>The bytes of field <paramref name="id"/>, or null.</summary>
        public byte[]? Get(byte id)
        {
            int i = Find(id);
            return i < 0 ? null : (byte[])_fields[i].Value.Clone();
        }

        /// <summary>This tail with <paramref name="known"/> fields added (a message's typed fields on writing); an id already here
        /// throws.</summary>
        internal MessageTail With(IEnumerable<KeyValuePair<byte, byte[]>> known)
        {
            var all = new List<KeyValuePair<byte, byte[]>>(_fields);
            all.AddRange(known);
            return all.Count == _fields.Length ? this : new MessageTail(all);
        }

        /// <summary>This tail without the ids <paramref name="isKnown"/> accepts (they become typed fields on reading).</summary>
        internal MessageTail Without(Func<byte, bool> isKnown)
        {
            var rest = new List<KeyValuePair<byte, byte[]>>();
            foreach (KeyValuePair<byte, byte[]> f in _fields) if (!isKnown(f.Key)) rest.Add(f);
            return rest.Count == _fields.Length ? this : new MessageTail(rest);
        }

        private int Find(byte id)
        {
            for (int i = 0; i < _fields.Length; i++) if (_fields[i].Key == id) return i;
            return -1;
        }

        internal void Write(ref SpanWriter w)
        {
            foreach (KeyValuePair<byte, byte[]> f in _fields)
            {
                w.U8(f.Key);
                w.U16((ushort)f.Value.Length);
                w.Bytes(f.Value);
            }
        }

        /// <summary>Reads fields to the end of the message: ids ascending from 1, each length within the message.</summary>
        internal static MessageTail Read(ref SpanReader r)
        {
            if (r.Rest.IsEmpty) return Empty;
            var fields = new List<KeyValuePair<byte, byte[]>>();
            int last = 0;
            while (!r.Rest.IsEmpty)
            {
                byte id = r.U8();
                if (id <= last) throw new FormatException("Tail field ids ascend from 1.");
                last = id;
                int length = r.U16();
                fields.Add(new KeyValuePair<byte, byte[]>(id, r.Bytes(length).ToArray()));
            }

            return new MessageTail(fields);
        }

        internal static KeyValuePair<byte, byte[]> Field(byte id, byte[] value) => new KeyValuePair<byte, byte[]>(id, value);
    }

    /// <summary>E30.b: a message of the frozen handshake floor (docs/UPDATES.md §2): its prefix never changes from protocol 8 on; it
    /// ends with a <see cref="MessageTail"/>.</summary>
    public abstract class FrozenMessage : Message
    {
        private protected FrozenMessage(MessageTail? tail) => Tail = tail ?? MessageTail.Empty;

        /// <summary>The tail fields this build does not know (its known ones are typed properties).</summary>
        public MessageTail Tail { get; }

        /// <summary>The typed tail fields this message writes (none by default).</summary>
        private protected virtual IEnumerable<KeyValuePair<byte, byte[]>> KnownFields() => Array.Empty<KeyValuePair<byte, byte[]>>();

        internal sealed override void WriteBody(ref SpanWriter w)
        {
            WritePrefix(ref w);
            Tail.With(KnownFields()).Write(ref w);
        }

        private protected abstract void WritePrefix(ref SpanWriter w);
    }
}
