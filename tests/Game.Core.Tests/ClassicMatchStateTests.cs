namespace Kunio.Game.Core.Tests;

public sealed class ClassicMatchStateTests
{
    [Theory]
    [InlineData(10)]
    [InlineData(11)]
    public void KeeperStudyChangesOnlyTheSelectedHealthByteInTheCopy(int player)
    {
        var live = new ClassicMatch(new ClassicPrgRom(new byte[ClassicPrgRom.Size]),
            Enumerable.Repeat((byte)0x63, ClassicMatch.StateSize).ToArray());
        byte[] source = live.SaveState(), copy = live.SaveState(), expected = source.ToArray();
        var observation = new ClassicMatchState(copy);
        expected[0x4E4 + player] = 0xCF;

        new ClassicMatchEditor(copy).SetHealth(player, 0xCF);

        Assert.Equal(expected, copy);
        Assert.Equal(0xCF, observation.Health(player));
        Assert.Equal(source, live.SaveState());
        live.LoadState(copy);
        Assert.Equal(expected, live.SaveState());
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(12)]
    [InlineData(255)]
    public void HealthEditsRejectNonPlayersWithoutWriting(int index)
    {
        byte[] image = new byte[ClassicMatch.StateSize];
        Assert.Throws<ArgumentOutOfRangeException>(() => new ClassicMatchEditor(image).SetHealth(index, 1));
        Assert.All(image, b => Assert.Equal(0, b));
    }

    [Fact]
    public void CompleteViewsBorrowOnlyTheCpuPrefixOfAnExtendedSnapshot()
    {
        var snapshot = new byte[ClassicMatch.StateSize + 37];
        snapshot.AsSpan(ClassicMatch.StateSize).Fill(0xB6);
        var match = new ClassicMatchState(snapshot);
        var field = match.Fields;
        var board = match.Scoreboard;
        var away = match.Team(1);
        var edit = new ClassicMatchEditor(snapshot);
        var expected = (byte[])snapshot.Clone();

        edit.SetSubscreen(2);
        edit.SetScore(1, 0x12);
        edit.SetFieldTune(0x51);
        snapshot[0x532 + 11] = 9;
        expected[0x59] = 2;
        expected[0x52F] = 0x12;
        expected[0x55A] = 0x51;
        expected[0x532 + 11] = 9;

        Assert.Equal(expected, snapshot);
        var frame = new byte[ClassicMatch.StateSize];
        match.CopyImageTo(frame);
        Assert.Equal(expected[..ClassicMatch.StateSize], frame);
        Assert.True(field.OnField && match.OnField);
        Assert.Equal(12, board.Goals(1));
        Assert.Equal(board.RightBcd, match.RightBcd);
        Assert.Equal(away.RosterIndex(5), match.RosterIndex(11));
        Assert.Equal(0x51, match.FieldTune);
    }

    [Fact]
    public void PrefixReadsRequireOnlyTheRequestedBytes()
    {
        var prefix = new byte[0x5D];
        prefix[0x57] = 0x20;
        prefix[0x5C] = 0x81;
        var view = new ClassicMatchState(prefix);
        new ClassicMatchEditor(prefix).SetSubscreen(2);
        Assert.True(view.Shootout && view.OnField && view.PauseFlag);
        Assert.Equal(0x81, view.Flags);
        Assert.Throws<ArgumentException>(() => { _ = new ClassicMatchState(prefix).Fields; });
        Assert.Throws<IndexOutOfRangeException>(() => { _ = new ClassicMatchState(prefix).Frame; });
    }

    [Fact]
    public void ControllerAssignmentsAreRawButPlayerEditsAreChecked()
    {
        var ram = new byte[ClassicMatch.StateSize];
        ram[0x56B] = 0xFF;
        var match = new ClassicMatchState(ram);
        Assert.Equal(0xFF, match.AssignedObject(3));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ClassicMatchState(ram).AssignedObject(4));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ClassicMatchEditor(ram).TransferPossession(0, 12));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ClassicMatchEditor(ram).GroundPlayer(-1));
        Assert.Equal(0, match.LastOwner);
    }

    [Fact]
    public void TransferAndGroundingDoNotChangeBallFlagsOrVelocity()
    {
        var ram = new byte[ClassicMatch.StateSize];
        Array.Fill(ram, (byte)0xFF);
        ram[0x492] = 0;
        ram[0x486 + 11] = 1;
        var expected = (byte[])ram.Clone();
        expected[0x4D6] = 11;
        expected[0x486] = 0xBF;
        expected[0x486 + 11] = 0x41;
        expected[0x373 + 11] = expected[0x386 + 11] = expected[0x399 + 11] = 0;
        var match = new ClassicMatchState(ram);
        var editor = new ClassicMatchEditor(ram);

        editor.TransferPossession(0, 11);
        editor.GroundPlayer(11);
        Assert.Equal(expected, ram);
        Assert.Equal(11, match.LastOwner);
        Assert.False(match.Held);
        Assert.Equal(-1, match.Fields.Carrier);
        Assert.Equal(0, match.Object(11).Z);
    }

    [Fact]
    public void DrawingProjectionAndMarkersStayInTheDrawingSample()
    {
        var live = new byte[ClassicMatch.StateSize];
        live[0xEC] = 0x12;
        live[0xED] = 3;
        live[0xEE] = 0xF1;
        live[0xEF] = 1;
        var picture = (byte[])live.Clone();
        var expected = (byte[])live.Clone();
        var editor = new ClassicMatchEditor(picture);
        var image = new ClassicMatchState(picture);

        editor.ProjectCamera(new ClassicMatchState(live));
        Assert.Equal(0x312, image.SpriteCameraX);
        editor.SetSpriteCameraX(0x234);
        editor.SetSpritePosition(18, -1, 0x10002, 0xF123);
        expected[0xF0] = 0x34;
        expected[0xF1] = 2;
        expected[0xF2] = 0xF1;
        expected[0xF3] = 1;
        expected[0x314 + 18] = expected[0x327 + 18] = 0xFF;
        expected[0x34D + 18] = 2;
        expected[0x386 + 18] = 0x23;
        expected[0x399 + 18] = 0xF1;
        Assert.Equal(expected, picture);
        Assert.Equal(0x312, image.CameraX);
        Assert.Equal(0x1F1, image.SpriteCameraY);
        Assert.Equal(0, new ClassicMatchState(live).SpriteCameraX);
    }

    [Fact]
    public void AudioReadsThePlayingBitAndOnlyEffectChannelsFourThroughEight()
    {
        var ram = new byte[ClassicMatch.StateSize];
        ram[0x700] = 0x51;
        ram[0x715 + 3] = ram[0x715 + 9] = 1;
        var match = new ClassicMatchState(ram);
        Assert.Equal(0, match.ActiveTune);
        Assert.Equal(0, match.EffectChannels);
        ram[0x7E5] = 0x82;
        ram[0x715 + 4] = ram[0x715 + 8] = 0x40;
        Assert.Equal(0x51, match.ActiveTune);
        Assert.Equal(0x110, match.EffectChannels);
    }
}
