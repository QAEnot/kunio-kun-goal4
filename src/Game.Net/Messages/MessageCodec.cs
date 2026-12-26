using System;

namespace Kunio.Game.Net.Messages
{
    /// <summary>
    /// The binary form of NETPLAY.md §3: one type byte, then the fields little-endian. <see cref="Read"/> takes exactly one message
    /// and rejects everything malformed (truncated, trailing bytes, unknown type, field out of range, bad UTF-8 or deflate) with
    /// <see cref="FormatException"/>: the bytes come from the network.
    /// </summary>
    public static class MessageCodec
    {
        /// <summary>Enough for any message (the largest is a Confirmed with 8 × 12 full commands, 6 170 bytes).</summary>
        public const int MaxSize = 8192;

        /// <summary>Writes <paramref name="message"/> to <paramref name="buffer"/>; returns the length. A short buffer throws
        /// <see cref="ArgumentException"/>.</summary>
        public static int Write(Message message, Span<byte> buffer)
        {
            if (message is null) throw new ArgumentNullException(nameof(message));
            var w = new SpanWriter(buffer);
            w.U8((byte)message.Type);
            message.WriteBody(ref w);
            return w.Position;
        }

        public static byte[] ToBytes(Message message)
        {
            Span<byte> buffer = stackalloc byte[MaxSize];
            return buffer.Slice(0, Write(message, buffer)).ToArray();
        }

        public static Message Read(ReadOnlySpan<byte> data)
        {
            var r = new SpanReader(data);
            Message message;
            try
            {
                message = (MessageType)r.U8() switch
                {
                    MessageType.Hello => Hello.ReadBody(ref r),
                    MessageType.Challenge => Challenge.ReadBody(ref r),
                    MessageType.Auth => Auth.ReadBody(ref r),
                    MessageType.Welcome => Welcome.ReadBody(ref r),
                    MessageType.Reject => Reject.ReadBody(ref r),
                    MessageType.LobbyState => LobbyState.ReadBody(ref r),
                    MessageType.LobbyRequest => LobbyRequest.ReadBody(ref r),
                    MessageType.PeerInfo => PeerInfo.ReadBody(ref r),
                    MessageType.MenuEdit => MenuEdit.ReadBody(ref r),
                    MessageType.Start => Start.ReadBody(ref r),
                    MessageType.Players => Players.ReadBody(ref r),
                    MessageType.ModList => ModList.ReadBody(ref r),             // E7.w
                    MessageType.ModRequest => ModRequest.ReadBody(ref r),
                    MessageType.ModChunk => ModChunk.ReadBody(ref r),
                    MessageType.ReportChunk => ReportChunk.ReadBody(ref r),
                    MessageType.RoomChat => RoomChat.ReadBody(ref r),
                    MessageType.LockerPreview => LockerPreview.ReadBody(ref r),
                    MessageType.Input => Input.ReadBody(ref r),
                    MessageType.Confirmed => Confirmed.ReadBody(ref r),
                    MessageType.Ping => Ping.ReadBody(ref r),
                    MessageType.CommandRequest => CommandRequest.ReadBody(ref r),
                    MessageType.PlayerPings => PlayerPings.ReadBody(ref r),
                    MessageType.ResyncRequest => ResyncRequest.ReadBody(ref r),
                    MessageType.State => State.ReadBody(ref r),
                    MessageType.Leave => Leave.ReadBody(ref r),
                    MessageType.Reconnect => Reconnect.ReadBody(ref r),
                    MessageType.Invite => InviteMessage.ReadBody(ref r),
                    MessageType.ServerNotice => ServerNotice.ReadBody(ref r),
                    MessageType.UpdateOffer => UpdateOffer.ReadBody(ref r),       // E30.b
                    MessageType.UpdateChoice => UpdateChoice.ReadBody(ref r),
                    MessageType.PackageRequest => PackageRequest.ReadBody(ref r),
                    MessageType.PackageChunk => PackageChunk.ReadBody(ref r),
                    MessageType.RoomInfo => RoomInfo.ReadBody(ref r),
                    var type => throw new FormatException($"Unknown message type 0x{(byte)type:X2}."),
                };
            }
            catch (ArgumentException e)                                  // a field out of range, bad UTF-8 (DecoderFallbackException)
            {
                throw new FormatException("Malformed message: " + e.Message, e);
            }

            r.End();
            return message;
        }
    }
}
