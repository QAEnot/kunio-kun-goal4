using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Kunio.Game.Net.Authentication;
using Kunio.Game.Net.Transport;
using LiteNetLib;
using Xunit.Abstractions;

namespace Kunio.Game.Net.Tests.Transport;

// Both builds see the same local link. The plain reference is a test-only LiteNetLib pair.
public sealed class DirectDeliveryTests
{
    private readonly ITestOutputHelper _output;
    public DirectDeliveryTests(ITestOutputHelper output) => _output = output;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DelayedLinkRetainsReliableDelivery(bool secure)
    {
        using var wire = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        wire.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        int port = ((IPEndPoint)wire.LocalEndPoint!).Port;
        var clock = Stopwatch.StartNew();
        var queue = new Queue<(long At, EndPoint Destination, byte[] Payload)>();
        int sent = 0, dropped = 0, ordered = 0, bulk = 0, input = 0;
        bool connected = false;
        int serverPort;
        const string address = "127.0.0.1";
        var key = RoomKey.FromText("local test");
        using var server = secure ? LiteNetTransport.Listen(0, () => key) : null;
        using var client = secure ? LiteNetTransport.Connect(address, port, key) : null;
        var hostListener = new EventBasedNetListener();
        var playerListener = new EventBasedNetListener();
        var plainHost = new NetManager(hostListener) { AutoRecycle = true };
        var plainPlayer = new NetManager(playerListener) { AutoRecycle = true };
        int peer = -1;
        NetPeer? plainPeer = null;
        byte[] large = Enumerable.Repeat((byte)51, 4106).ToArray();
        void Arrived(ReadOnlySpan<byte> data)
        {
            switch (data.Length)
            {
                case 48: Assert.Equal(ordered++, BitConverter.ToInt32(data)); break;
                case 4106: Assert.Equal(large, data.ToArray()); bulk++; break;
                case 16: input++; break;
                default: Assert.Fail("Unexpected message size."); break;
            }
        }
        try
        {
            if (secure)
            {
                serverPort = server!.LocalPort;
                server.Received += (_, _, data) => Arrived(data.Span);
                client!.Connected += p => { peer = p; connected = true; };
            }
            else
            {
                hostListener.ConnectionRequestEvent += r => r.Accept();
                hostListener.NetworkReceiveEvent += (_, reader, _, _) => Arrived(reader.GetRemainingBytes());
                playerListener.PeerConnectedEvent += p => { plainPeer = p; connected = true; };
                Assert.True(plainHost.Start());
                Assert.True(plainPlayer.Start());
                serverPort = plainHost.LocalPort;
                plainPlayer.Connect(address, port, "");
            }

            var host = new IPEndPoint(IPAddress.Loopback, serverPort);
            EndPoint? player = null;
            byte[] buffer = new byte[2048];
            void Pump()
            {
                while (wire.Available > 0)
                {
                    EndPoint from = new IPEndPoint(IPAddress.Any, 0);
                    int n = wire.ReceiveFrom(buffer, ref from);
                    if (!host.Equals(from)) player = from;
                    if (connected && ++sent % 11 == 0) { dropped++; continue; }
                    queue.Enqueue((clock.ElapsedMilliseconds + 4, host.Equals(from) ? player! : host, buffer[..n]));
                }
                while (queue.TryPeek(out var packet) && packet.At <= clock.ElapsedMilliseconds)
                {
                    queue.Dequeue();
                    wire.SendTo(packet.Payload, packet.Destination);
                }
                if (secure) { server!.Poll(); client!.Poll(); }
                else { plainHost.PollEvents(); plainPlayer.PollEvents(); }
                Thread.Sleep(1);
            }

            while (!connected && clock.ElapsedMilliseconds < 8000) Pump();
            Assert.True(connected);
            long start = clock.ElapsedMilliseconds;
            for (int i = 0; i < 32; i++)
            {
                byte[] small = new byte[48];
                BitConverter.TryWriteBytes(small, i);
                if (secure)
                {
                    client!.Send(peer, Channels.Reliable, small);
                    client.Send(peer, Channels.Unreliable, new byte[16]);
                    client.Send(peer, Channels.Bulk, large);
                }
                else
                {
                    plainPeer!.Send(small, DeliveryMethod.ReliableOrdered);
                    plainPeer.Send(new byte[16], DeliveryMethod.Unreliable);
                    plainPeer.Send(large, DeliveryMethod.ReliableUnordered);
                }
                Pump();
            }
            while ((ordered != 32 || bulk != 32) && clock.ElapsedMilliseconds - start < 10000) Pump();
            _output.WriteLine($"DTLS={secure} setup={start} ms delivery={clock.ElapsedMilliseconds-start} ms dropped={dropped}/{sent} input={input}");
            Assert.True(dropped > 0);
            Assert.Equal(32, ordered);
            Assert.Equal(32, bulk);
            Assert.InRange(input, 1, 32);
        }
        finally
        {
            if (!secure) { plainHost.Stop(); plainPlayer.Stop(); }
        }
    }
}
