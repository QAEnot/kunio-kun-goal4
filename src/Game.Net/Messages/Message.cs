namespace Kunio.Game.Net.Messages
{
    /// <summary>
    /// A protocol message of NETPLAY.md §3. Messages are immutable and valid by construction: a constructor rejects a field out of
    /// range with <see cref="System.ArgumentException"/>, so <see cref="MessageCodec.Write"/> can always encode it and
    /// <see cref="MessageCodec.Read"/> rejects every byte string <see cref="MessageCodec.Write"/> cannot produce.
    /// </summary>
    public abstract class Message
    {
        private protected Message() { }

        public abstract MessageType Type { get; }

        /// <summary>Channel of NETPLAY.md §2: 0 reliable ordered, 1 unreliable, 2 reliable unordered (E30.g: PackageRequest and
        /// PackageChunk, so a download never holds back the lobby).</summary>
        public int Channel => Type == MessageType.Input || Type == MessageType.Confirmed || Type == MessageType.Ping || Type == MessageType.PlayerPings ? 1
            : Type == MessageType.PackageRequest || Type == MessageType.PackageChunk ? 2 : 0;

        /// <summary>Writes the fields after the type byte.</summary>
        internal abstract void WriteBody(ref SpanWriter w);
    }
}
