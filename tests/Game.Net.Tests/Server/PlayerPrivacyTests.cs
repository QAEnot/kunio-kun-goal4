using System.Text;
using Kunio.Game.Net.Client;
using Kunio.Game.Net.Messages;
using Transfer = Kunio.Game.Net.Tests.Update.UpdateTransferTests;

namespace Kunio.Game.Net.Tests.Server;

public sealed class PlayerPrivacyTests
{
    [Theory]
    [InlineData('0', 32)]
    [InlineData('я', 16)]
    public void HelloLimitsEncodedBytes(char digit, int count)
    {
        string name = new(digit, count);
        Assert.Equal(name, FieldPaste.Clean(FieldPaste.PlayerName, name)!.Value);
        var hello = new Hello(Hello.CurrentProtocol, "", name);
        byte[] wire = MessageCodec.ToBytes(hello);
        Assert.Equal(name, Assert.IsType<Hello>(MessageCodec.Read(wire)).PlayerName);
        foreach (string invalid in new[] { name + digit, new string('1', 100_000) })
        {
            Assert.Null(FieldPaste.Clean(FieldPaste.PlayerName, invalid));
            Assert.Throws<ArgumentException>(() => new Hello(Hello.CurrentProtocol, "", invalid));
        }
        // One byte of type, two of protocol, empty game version and the player name length.
        Assert.Equal(32, wire[4]);
        wire[4] = 33;
        Assert.Throws<FormatException>(() => MessageCodec.Read(wire.Append((byte)1).ToArray()));
        wire[4] = 32;
        wire[5] = 0xff;
        Assert.Throws<FormatException>(() => MessageCodec.Read(wire));
    }

    [Fact]
    public void AddressesStayInTheAdministrativeSnapshot()
    {
        var room = new ServerCoreTests.Room();
        string name = new('1', 32);
        var player = room.Join(name);
        var watcher = room.Join("watch", HelloRole.Watch);
        var info = Transfer.Join(room, new Transfer.Peer(room, "summary", protocol: Hello.CurrentProtocol + 1));
        room.Pump(1100, info.Transport.Poll);
        var people = new[] { player, watcher };
        var snapshot = room.Core.AdminSnapshot();
        foreach (var client in people)
        {
            string address = client.Transport.LocalAddress;
            Assert.Contains(snapshot.Players, p => p.Address == address && p.Id == client.PlayerId);
            foreach (var packet in people.SelectMany(p => p.Received).Concat(info.Received))
                Assert.DoesNotContain(address, Encoding.UTF8.GetString(MessageCodec.ToBytes(packet)));
            var list = client.Got<Players>().Last();
            Assert.Equal(new[] { name, "watch" }, list.Entries.Select(e => e.Name));
            var expected = new List<byte> { (byte)MessageType.Players, 2 };
            foreach (var entry in list.Entries) Add(expected, entry.PlayerId, entry.Flags, entry.Name);
            Assert.Equal(expected, MessageCodec.ToBytes(list));
        }

        Assert.Empty(info.Got<Players>());
        var summary = info.Got<RoomInfo>().Last();
        var rows = RoomInfoRecord.Read(summary).Players!;
        Assert.Equal(new[] { name, "watch" }, rows.Select(p => p.Name));
        var fields = new List<byte> { 2 };
        foreach (var row in rows) Add(fields, row.Side, row.Flags, row.Name);
        Assert.Equal(fields, summary.Tail.Get(RoomInfoRecord.PlayersField));
    }

    private static void Add(List<byte> bytes, byte first, byte flags, string name)
    {
        var text = Encoding.UTF8.GetBytes(name);
        bytes.AddRange(new[] { first, flags, (byte)text.Length });
        bytes.AddRange(text);
    }
}
