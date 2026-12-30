namespace Kunio.Game.Core.Tests;

public sealed class ClassicMenuStateTests
{
    [Fact]
    public void MenuAndMatchViewsShareCursorAndScriptBytes()
    {
        var image = new byte[ClassicMatch.StateSize];
        var menu = new ClassicMenuState(image);
        var cpu = ClassicImage.From(image);

        menu.CursorAt(1) = 3;
        menu.CursorAt(2) = 4;
        menu.ScriptStep = 12;
        menu.Password(0xFF) = 0x5D;

        Assert.Equal(3, menu.Slot);
        Assert.Equal(4, menu.Team);
        Assert.Equal(4, cpu.ShootoutCounter);
        Assert.Equal(12, cpu.Slot(1).AnimationFrame);
        Assert.Equal(0x5D, image[0x56D]);
    }

    [Fact]
    public void TextAndUploadFieldsPreserveOverlappingBoundaries()
    {
        var image = new byte[ClassicMatch.StateSize];
        var menu = new ClassicMenuState(image);

        menu.Text.PlayerName[5] = 0xF8;
        menu.First.Tile(32) = 0x22;
        menu.Second.Tile(32) = 0x24;

        Assert.Equal(0xF8, menu.Text.ItemName[0]);
        Assert.Equal(0x22, menu.Second.AddressHigh);
        Assert.Equal(0x24, menu.Third.AddressHigh);
    }

    [Fact]
    public void InvalidSecondUploadConsumesItsIncrementBeforeStopping()
    {
        var image = new byte[ClassicMatch.StateSize];
        image[0x4C] = 0x80;
        image[0x691] = image[0x692] = 4;
        image[0x693] = 0x20;
        image[0x6B6] = 0x22;
        image[0x6B8] = 0x21;
        image[0x6D9] = 0x24;

        Assert.Throws<NotSupportedException>(() => ClassicVramFlush.Effects(image));

        Assert.Equal(0x84, image[0x4C]);
        Assert.Equal(0xFF, image[0x693]);
        Assert.Equal(0, image[0x691]);
        Assert.Equal(0x22, image[0x6B6]);
        Assert.Equal(4, image[0x692]);
        Assert.Equal(0x24, image[0x6D9]);
    }

    [Fact]
    public void TitleClearPreservesBothBytesAdjacentToTheTextWorkspace()
    {
        var image = Enumerable.Repeat((byte)0xCC, ClassicMatch.StateSize).ToArray();
        var expected = image.ToArray();
        Array.Clear(expected, 0x601, 0x8E);
        Array.Clear(expected, 0x300, 0x300);

        new ClassicMenuState(image).ClearTitleWorkspace();

        Assert.Equal(expected, image);
    }

    [Fact]
    public void PageFillMirrorsThePageButRetainsTheOriginalPointer()
    {
        var image = Enumerable.Repeat((byte)0xCC, ClassicMatch.StateSize).ToArray();
        var expected = image.ToArray();
        Array.Fill(expected, (byte)0xE2, 0x200, 0x100);
        Array.Clear(expected, 0x100, 0x80);
        expected[0x0C] = 0;
        expected[0x0D] = 9;

        ClassicPowerOn.FillPages(image, 0xE2, 10, 10);

        Assert.Equal(expected, image);
    }
}
