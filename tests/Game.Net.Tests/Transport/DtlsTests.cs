using System.Collections.Concurrent;
using System.Net;
using Kunio.Game.Net.Authentication;
using Kunio.Game.Net.Transport;

namespace Kunio.Game.Net.Tests.Transport;

public sealed class DtlsTests
{
    private static readonly IPEndPoint A = new(IPAddress.Loopback, 10101), B = new(IPAddress.Loopback, 10102);

    private static byte[] Receive(DtlsLayer layer, IPEndPoint remote, byte[] packet)
    {
        byte[] buffer = new byte[1536];
        packet.CopyTo(buffer, 0);
        int n = packet.Length;
        layer.ProcessInboundPacket(ref remote, ref buffer, ref n);
        return buffer[..n];
    }

    private static byte[] Send(DtlsLayer layer, IPEndPoint remote, byte[] data)
    {
        int n = data.Length, offset = 0;
        layer.ProcessOutBoundPacket(ref remote, ref data, ref offset, ref n);
        return data[offset..(offset + n)];
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AuthenticatesBeforeDelivery(bool matching)
    {
        var toServer = new ConcurrentQueue<byte[]>();
        var toClient = new ConcurrentQueue<byte[]>();
        using var server = new DtlsLayer(true, () => RoomKey.FromText("room"), (_, bytes) => toClient.Enqueue(bytes));
        using var client = new DtlsLayer(false, () => RoomKey.FromText(matching ? "room" : "other"), (_, bytes) => toServer.Enqueue(bytes));
        byte[] data = Enumerable.Repeat((byte)42, 100).ToArray();
        Assert.Empty(Send(client, B, data));
        Assert.Empty(Receive(server, A, data));
        client.Begin(B);
        Assert.True(SpinWait.SpinUntil(() =>
        {
            while (toServer.TryDequeue(out var first)) Assert.Empty(Receive(server, A, first));
            while (toClient.TryDequeue(out var second)) Assert.Empty(Receive(client, B, second));
            return client.Ready || client.Failed;
        }, 8000));
        Assert.Equal(matching, client.Ready);
        if (!matching) { Assert.Empty(Send(client, B, data)); return; }
        var packet = Send(client, B, data);
        Assert.True(packet.Length > data.Length);
        Assert.False(packet.AsSpan().IndexOf(data) >= 0);
        Assert.Equal(data, Receive(server, A, packet));
        Assert.Empty(Receive(server, A, packet));
        Assert.Equal(data, Receive(client, B, Send(server, A, data)));
        var changed = Send(server, A, data);
        changed[^1] ^= 1;
        Assert.Empty(Receive(client, B, changed));
    }
}
