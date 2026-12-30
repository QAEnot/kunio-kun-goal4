using Kunio.Nes.Oracle;

namespace Kunio.Game.Core.Tests;

public sealed class ClassicFieldStateTests
{
    [Fact]
    public void EverySlotReadsLiveBytesAndWritesOnlyTheSelectedWords()
    {
        byte[] raw = new byte[ClassicMatch.StateSize];
        for (int i = 0; i < raw.Length; i++) raw[i] = (byte)(i * 37 + 13);
        var field = new ClassicFieldState(raw);
        var edit = new ClassicFieldEditor(raw);
        for (int i = 0; i <= 12; i++)
        {
            var obj = i == 12 ? field.Ball : field.Player(i);
            Assert.Equal(raw[0x314 + i] | raw[0x327 + i] << 8, obj.X);
            Assert.Equal(raw[0x34D + i] | raw[0x360 + i] << 8, obj.Y);
            Assert.Equal(raw[0x386 + i] | raw[0x399 + i] << 8, obj.Z);
            var expected = raw.ToArray();
            expected[0x314 + i] = 0xFE;
            expected[0x327 + i] = 0xFF;
            expected[0x34D + i] = 0x02;
            expected[0x360 + i] = 0;
            edit.SetGroundPosition(i, -2, 0x10002);
            Assert.Equal(expected, raw);
            Assert.Equal(0xFFFE, obj.X);
            Assert.Equal(2, obj.Y);
            expected[0x3E8 + i] = 0xCD;
            expected[0x3F6 + i] = 0xAB;
            expected[0x404 + i] = 0x01;
            expected[0x412 + i] = 0x80;
            edit.SetPlanarVelocity(i, 0xABCD, 0x8001);
            Assert.Equal(expected, raw);
            Assert.Equal(0xABCD, obj.VelocityX);
            Assert.Equal(0x8001, obj.VelocityY);
            edit.SetX(i, -1);
            expected[0x314 + i] = 0xFF;
            expected[0x327 + i] = 0xFF;
            Assert.Equal(expected, raw);
            Assert.Equal(0xFFFF, obj.X);
            edit.SetY(i, -2);
            expected[0x34D + i] = 0xFE;
            expected[0x360 + i] = 0xFF;
            Assert.Equal(expected, raw);
            Assert.Equal(0xFFFE, obj.Y);
            edit.SetZ(i, -3);
            expected[0x386 + i] = 0xFD;
            expected[0x399 + i] = 0xFF;
            Assert.Equal(expected, raw);
            Assert.Equal(0xFFFD, obj.Z);
            edit.SetVelocityX(i, -4);
            expected[0x3E8 + i] = 0xFC;
            expected[0x3F6 + i] = 0xFF;
            Assert.Equal(expected, raw);
            Assert.Equal(0xFFFC, obj.VelocityX);
            edit.SetVelocityY(i, -5);
            expected[0x404 + i] = 0xFB;
            expected[0x412 + i] = 0xFF;
            Assert.Equal(expected, raw);
            Assert.Equal(0xFFFB, obj.VelocityY);
            edit.SetVelocityZ(i, -6);
            expected[0x420 + i] = 0xFA;
            expected[0x42E + i] = 0xFF;
            Assert.Equal(expected, raw);
            Assert.Equal(0xFFFA, obj.VelocityZ);
            raw[0x74 + i] = 0xFF;
            Assert.False(obj.Active);
            raw[0x74 + i] = 0x80;
            Assert.True(obj.Active);
        }
    }

    [Fact]
    public void ALastTouchAloneDoesNotImplyPossession()
    {
        var ram = new byte[ClassicMatch.StateSize];
        var field = new ClassicFieldState(ram);
        ram[0x4D6] = 11;
        Assert.Equal(-1, field.Carrier);
        ram[0x492] = 0xC0;
        Assert.Equal(11, field.Carrier);
        ram[0x4D6] = 12;
        Assert.Equal(-1, field.Carrier);
        ram[0x4D6] = 0xFF;
        Assert.Equal(-1, field.Carrier);
    }

    [Fact]
    public void MovementAndRequestedAnglesAreIndependentOfFacingAndOtherSlots()
    {
        var ram = new byte[ClassicMatch.StateSize];
        var editor = new ClassicFieldEditor(ram);
        var player = new ClassicFieldState(ram).Player(11);
        ram[0x4A3 + 11] = 0x80;
        var expected = (byte[])ram.Clone();
        editor.SetNewAngle(11, 0xFF);
        editor.SetMovementAngle(11, 0x40);
        expected[0x4B0 + 11] = 0xFF;
        expected[0x496 + 11] = 0x40;

        Assert.Equal(0xFF, player.NewAngle);
        Assert.Equal(0x80, player.Facing);
        Assert.Equal(expected, ram);
    }

    [Fact]
    public void RejectsWrongImagesAndOutOfRangeSlotsBeforeWriting()
    {
        byte[] raw = new byte[ClassicMatch.StateSize];
        Assert.Throws<ArgumentException>(() => new ClassicFieldState(new byte[raw.Length + 1]));
        Assert.Throws<ArgumentException>(() => new ClassicFieldEditor(raw.AsSpan(1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ClassicFieldState(raw).Player(12));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ClassicFieldState(raw).Object(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ClassicFieldEditor(raw).SetGroundPosition(13, 1, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ClassicFieldEditor(raw).SetPlanarVelocity(-1, 1, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ClassicFieldEditor(raw).SetMovementAngle(13, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ClassicFieldEditor(raw).SetNewAngle(-1, 1));
        Assert.Equal(new byte[raw.Length], raw);
    }

    [SkippableFact]
    public void ExistingViewsFollowSnapshotLoadsWithoutChangingSerializedBytesOrHash()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var raw = new byte[ClassicMatch.StateSize];
        raw[0x320] = 0xF9;
        raw[0x333] = 1;
        var match = new ClassicMatch(new ClassicPrgRom(LocalAssets.Rom!.Prg), raw);
        var snapshot = match.SaveState();
        ulong hash = match.Hash();
        var ball = new ClassicFieldState(match.Ram).Ball;
        Assert.Equal(505, ball.X);
        raw[0x333] = 0;
        match.LoadState(raw);
        Assert.Equal(249, ball.X);
        match.LoadState(snapshot);
        Assert.Equal(505, ball.X);
        Assert.Equal(snapshot, match.SaveState());
        Assert.Equal(hash, match.Hash());
    }

    [Fact]
    public void AccessAndWritesAllocateNoManagedStorageAfterWarmup()
    {
        static int Run(byte[] raw)
        {
            int sum = 0;
            for (int i = 0; i < 1000; i++)
            {
                var state = new ClassicFieldState(raw);
                var edit = new ClassicFieldEditor(raw);
                edit.SetGroundPosition(i % 12, i, -i);
                sum += state.Player(i % 12).X + state.Ball.Y;
            }
            return sum;
        }
        byte[] ram = new byte[ClassicMatch.StateSize];
        Run(ram);
        long before = GC.GetAllocatedBytesForCurrentThread();
        int sum = Run(ram);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(499500, sum);
        Assert.Equal(0, allocated);
    }
}
