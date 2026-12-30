namespace Kunio.Game.Core.Tests;

public sealed class ClassicImageTests
{
    [Theory]
    [InlineData(0, 0)]
    [InlineData(3, 3)]
    [InlineData(256, 256)]
    [InlineData(2048, 256)]
    public void ScratchRespectsBothImageLengthAndZeroPage(int length, int limit)
    {
        var image = new byte[length];
        byte Read(int index) => new ClassicImage(image).Scratch[index];
        void Write(int index) => new ClassicImage(image).Scratch[index] = 0xD5;
        foreach (int index in new[] { -1, limit, int.MinValue, int.MaxValue })
        {
            Assert.Throws<IndexOutOfRangeException>(() => Read(index));
            Assert.Throws<IndexOutOfRangeException>(() => Write(index));
        }
        if (limit == 0) return;
        var scratch = new ClassicImage(image).Scratch;
        Write(limit - 1);
        Assert.Equal(0xD5, scratch[limit - 1]);
        scratch.Write24(limit - 3, 0xABCDEF);
        Assert.Equal(0xABCDEF, scratch.Read24(limit - 3));
        Assert.Equal(0xABCD, scratch.Word(limit - 2).Value);
        Assert.Equal(0xAB, Read(limit - 1));
        Assert.Throws<IndexOutOfRangeException>(() => new ClassicImage(image).Scratch.Word(limit - 1).Value);
        Assert.Throws<IndexOutOfRangeException>(() => new ClassicImage(image).Scratch.Read24(limit - 2));
        Assert.Throws<IndexOutOfRangeException>(() => new ClassicImage(image).Scratch.Write24(limit - 2, 0x654321));
        Assert.Equal(0x4321, scratch.Word(limit - 2).Value);
        Assert.Equal(0x4321, scratch.Read16(limit - 2));
        scratch.Write16(limit - 2, -2);
        Assert.Equal(0xFFFE, scratch.Word(limit - 2).Value);
        Assert.Throws<IndexOutOfRangeException>(() => new ClassicImage(image).Scratch.Read16(limit - 1));
        Assert.Throws<IndexOutOfRangeException>(() => new ClassicImage(image).Scratch.Write16(limit - 1, 0x9876));
        Assert.Equal(0x76, scratch[limit - 1]);
        Assert.All(image.Skip(limit), value => Assert.Equal(0, value));
    }

    [Fact]
    public void ColumnPassesShareSlotStorageAndStopAtTheLastEntry()
    {
        var image = Enumerable.Repeat((byte)0xD5, ClassicMatch.StateSize).ToArray();
        var cpu = new ClassicImage(image);
        var reader = new ClassicImageReader(image);
        cpu.VisibilityFlags.Clear();
        cpu.PlayerAiTimers.Fill(0x20);
        cpu.PlayerAiOrders.Clear();
        for (int i = 0; i < 19; i++) Assert.Equal(0, cpu.Slot(i).Visibility);
        Assert.Equal(0xD5, cpu.Slot(19).Visibility);
        for (int i = 0; i < ClassicFieldState.PlayerCount; i++)
        {
            Assert.Equal(0x20, cpu.Slot(i).AiTimer);
            Assert.Equal(0, cpu.Slot(i).AiOrder);
            cpu.Slot(i).Movement = (byte)i;
            Assert.Equal(i, cpu.MovementAt(i));
        }
        cpu.Team(0).SideFlags = 0x80;
        cpu.Team(1).SideFlags = 1;
        Assert.Equal(0x80, reader.SideFlagsAt(0));
        Assert.Equal(1, reader.SideFlagsAt(1));
        Assert.Equal(ClassicFieldState.PlayerCount, cpu.PlayerAiTimers.Length);
        Assert.Equal(ClassicFieldState.PlayerCount, cpu.PlayerAiOrders.Length);
    }

    [Fact]
    public void SplitWordsWrapAndDoNotTouchTheFractionOrTheOtherAxis()
    {
        byte[] image = Enumerable.Repeat((byte)0xD5, ClassicMatch.StateSize).ToArray();
        var cpu = new ClassicImage(image);
        var field = new ClassicFieldState(image);
        var expected = image.ToArray();

        cpu.Ball.XWord.Write(0x1FFFF);
        cpu.Ball.XWord.Add(2);
        cpu.Slot(11).VelocityYWord.Write(-3);
        cpu.Slot(11).VelocityYWord.HalveSigned();
        cpu.WindX.Write(0xA1B2);
        cpu.WindY.Write(-2);
        cpu.WindY.Negate();

        expected[0x320] = 1;
        expected[0x333] = 0;
        expected[0x404 + 11] = 0xFE;
        expected[0x412 + 11] = 0xFF;
        expected[0x600] = 0xB2;
        expected[0x5FF] = 0xA1;
        expected[0x602] = 2;
        expected[0x601] = 0;
        Assert.Equal(expected, image);
        Assert.Equal(1, field.Ball.X);
        Assert.Equal(0xFFFE, field.Player(11).VelocityY);
    }

    [Fact]
    public void OffRosterOffsetsAndHardwareMirrorsStayLive()
    {
        byte[] image = new byte[ClassicMatch.StateSize];
        var cpu = new ClassicImage(image);
        var read = new ClassicImageReader(image);
        cpu.Slot(0xEA).StateFlags = 0x80;
        cpu.Slot(0xFF).QueuedAction = 0x51;
        cpu.Slot(18).XHigh = 0x7D;
        cpu.Mirrored(0x1FFF) = 0x9B;
        Assert.Equal(0x80, image[0x570]);
        Assert.Equal(0x51, image[0x578]);
        Assert.Equal(0x7D, image[0x339]);
        Assert.Equal(0x9B, image[0x7FF]);
        Array.Clear(image);
        Assert.Equal(0, read.Slot(0xEA).StateFlags);
        Assert.Equal(0, read.Slot(18).XHigh);
        Assert.Equal(0, read.SoundRequest);
    }

    [Fact]
    public void EmptyNearestListUsesAbsoluteIndexingIntoPageOne()
    {
        byte[] image = new byte[ClassicMatch.StateSize];
        image[0x29] = 1;
        image[0x2B] = 0xA5;
        ClassicAiMath.Nearest(image);
        Assert.Equal(0xFF, image[0x12B]);
        Assert.Equal(0xA5, image[0x2B]);
    }

    [Fact]
    public void CameraProjectionStaysSeparateUntilTheApplyStep()
    {
        byte[] image = new byte[ClassicMatch.StateSize];
        var cpu = new ClassicImage(image);
        var view = new ClassicMatchState(image);
        cpu.Camera.ProjectionXWord.Write(0x145);
        cpu.Camera.ProjectionYWord.Write(0xAF);
        Assert.Equal(0, view.CameraX);
        Assert.Equal(0, view.CameraY);
        Assert.Equal(0x145, view.SpriteCameraX);
        Assert.Equal(0xAF, view.SpriteCameraY);
        ClassicCamera.Apply(image);
        Assert.Equal(0x145, view.CameraX);
        Assert.Equal(0xAF, view.CameraY);
    }
}
