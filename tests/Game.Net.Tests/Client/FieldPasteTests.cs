using Kunio.Game.Net.Client;
using Xunit;

namespace Kunio.Game.Net.Tests.Client;

/// <summary>E31.b: clipboard text checked per field of the network screen.</summary>
public sealed class FieldPasteTests
{
    [Theory]
    [InlineData("192.168.0.10", "192.168.0.10", null)]
    [InlineData("  10.0.0.1 \r\n", "10.0.0.1", null)]
    [InlineData("kunio.example.org", "kunio.example.org", null)]
    [InlineData("147.45.108.34:7777", "147.45.108.34", "7777")]
    [InlineData("host-1:9000", "host-1", "9000")]
    [InlineData("fe80::1", "fe80::1", null)]
    [InlineData("[2001:db8::5]:7000", "2001:db8::5", "7000")]
    [InlineData("[::1]", "::1", null)]
    [InlineData("10.0.0.1\nsecond line", "10.0.0.1", null)]
    public void AddressesAreTakenWithTheirPort(string clipboard, string value, string? port)
    {
        PastedText? p = FieldPaste.Clean(FieldPaste.Address, clipboard);
        Assert.NotNull(p);
        Assert.Equal(value, p!.Value);
        Assert.Equal(port, p.Port);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    [InlineData("http://host/path")]
    [InlineData("адрес.рф")]
    [InlineData("host:0")]
    [InlineData("host:70000")]
    [InlineData("host:port")]
    [InlineData(":7777")]
    [InlineData("[::1")]
    [InlineData("a b")]
    [InlineData("tab\there")]
    [InlineData(".hidden")]
    public void BadAddressesAreRefused(string? clipboard) => Assert.Null(FieldPaste.Clean(FieldPaste.Address, clipboard));

    [Theory]
    [InlineData("7777", true)]
    [InlineData(" 65535 ", true)]
    [InlineData("1", true)]
    [InlineData("0", false)]
    [InlineData("65536", false)]
    [InlineData("77a", false)]
    [InlineData("-5", false)]
    public void PortsAreDigitsInRange(string clipboard, bool ok) => Assert.Equal(ok, FieldPaste.Clean(FieldPaste.Port, clipboard) != null);

    [Fact]
    public void NamesAndKeysTakePrintableTextWithinTheLimit()
    {
        Assert.Equal("Кунио-кун 2", FieldPaste.Clean(FieldPaste.PlayerName, "Кунио-кун 2")!.Value);
        Assert.Equal("secret key!", FieldPaste.Clean(FieldPaste.Key, "secret key!")!.Value);
        Assert.Equal("Сервер Васи", FieldPaste.Clean(FieldPaste.ConfigName, "Сервер Васи\nmore")!.Value);
        Assert.Null(FieldPaste.Clean(FieldPaste.Key, new string('k', 33)));
        Assert.NotNull(FieldPaste.Clean(FieldPaste.Key, new string('k', 32)));
        Assert.Null(FieldPaste.Clean(FieldPaste.PlayerName, new string('я', 17)));   // 34 UTF-8 bytes
        Assert.NotNull(FieldPaste.Clean(FieldPaste.PlayerName, new string('я', 16)));
        Assert.Null(FieldPaste.Clean(FieldPaste.PlayerName, "a\u0007b"));
        Assert.Null(FieldPaste.Clean(FieldPaste.PlayerName, "\U0001F600"));         // no glyph: emoji refused
    }
}
