using Kunio.Game.Core;
using Kunio.Game.Presentation.Port;

namespace Kunio.Game.Presentation.Tests;

public sealed class ClassicVideoStateTests
{
    [Fact]
    public void EmptyLengthTransferSeesTheFollowingQueueHeadersAndTheLastByte()
    {
        var ram = new byte[ClassicMatch.StateSize];
        var video = new ClassicVideoState(ram);
        var attributes = video.Attributes;
        var menu = new ClassicMenuState(ram);

        menu.Second.AddressHigh = 0x2A;
        menu.Third.AddressHigh = 0x3F;
        ram[0x7DB] = 0xAB;

        Assert.Equal(0x2A, attributes.Tile(0x20));
        Assert.Equal(0x3F, attributes.Tile(0x43));
        Assert.Equal(0x3F, video.Graphics.Tile(0x20));
        Assert.Equal(0xAB, video.Palette.Tile(255));
    }

    [Fact]
    public void SpriteListWrapsOnlyForZeroPageIndexing()
    {
        var ram = new byte[ClassicMatch.StateSize];
        var game = new ClassicImage(ram);
        var video = new ClassicVideoState(ram);

        video.SpriteOrderWrapped(0x60) = 0x17;
        game.SpriteList(0x60) = 0x26;
        game.OamX(0xFC) = 0x3A;

        Assert.Equal(0x17, ram[1]);
        Assert.Equal(0x26, ram[0x101]);
        Assert.Equal(0x3A, video.OamPage[255]);
    }

    [Fact]
    public void FourthFootprintBlockExtendsPastTheTwelvePlayerTargets()
    {
        var ram = new byte[ClassicMatch.StateSize];
        var video = new ClassicVideoState(ram);
        ram[0x62C] = 0x31;
        ram[0x62F] = 0x47;

        Assert.Equal(0x31, video.FootprintTiles[12]);
        Assert.Equal(0x47, video.FootprintTiles[15]);
    }

    [Fact]
    public void MenuFootprintCursorsShareTheMatchAddressList()
    {
        var ram = new byte[ClassicMatch.StateSize];
        var game = new ClassicImage(ram);
        var video = new ClassicVideoState(ram);

        game.FootprintHigh(0) = 2;
        video.FootprintIndex = 0x83;
        video.FootprintAddressLow = 0x31;
        video.FootprintAddressHigh = 0x24;
        video.FootprintPicture = 1;

        Assert.Equal(2, video.FootprintMode);
        Assert.Equal(new byte[] { 2, 0x83, 0x31, 0x24 }, ram[0x5E8..0x5EC]);
        Assert.Equal(1, game.FootprintLow(1));
    }
}
