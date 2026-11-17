using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

public class ClassicActionMotionTests
{
    private readonly ITestOutputHelper _output;
    public ClassicActionMotionTests(ITestOutputHelper output) => _output = output;
    public static IEnumerable<object[]> Entries() => new ushort[]
        { 0xAA19, 0xAA14, 0xAAC8, 0xAAC3, 0x9927, 0x994C, 0x99EB, 0x9A7A, 0x9CE4, 0x9CF8, 0x9D19,
          0xB7BA, 0xB8AC, 0x9F9B, 0xCDCB, 0x9D29, 0xA1F7 }
        .Select(a => new object[] { a });

    internal static void RunCore(ushort entry, byte[] ram, byte x, byte a, ClassicPrgRom prg, byte incomingY = 0)
    {
        switch (entry)
        {
            case 0x9CC9: ClassicBallMotion.Stop(ram, x); break;
            case 0x9609: ClassicBallMotion.UpdateElectricTimer(ram, x); break;
            case 0xB8C5: ClassicBallBounds.Run(ram, x, prg); break;
            case 0xB2A4: ClassicBallCollision.TouchWeather(ram, x, prg); break;
            case 0xBA31: ClassicBallBounds.Goal(ram, x, prg); break;
            case 0xABB3: ClassicLinkedPlayers.CopyCommands(ram); break;
            case 0xABDE: ClassicLinkedPlayers.SyncPositions(ram); break;
            case 0xEB8C: ClassicSpriteOrder.Append(ram, x, prg); break;
            case 0xD5EF: ClassicSpritePalette.SelectForBall(ram, x, prg); break;
            case 0xD0D5: ClassicSpritePalette.BuildBuffer(ram, prg); break;
            case 0x9856: ClassicBallMotion.ResetPower(ram); break;
            case 0x94D9: ClassicBallRoll.ApplyFriction(ram, x, a, prg); break;
            case 0xB1D3: ClassicBallCollision.FindContact(ram, x, prg); break;
            case 0xAD41: ClassicBallContact.Apply(ram, x, incomingY, prg); break;
            case 0xB217: ClassicBallCollision.FindCarrierContact(ram, x, prg); break;
            case 0x9FE0: ClassicBallCarry.Release(ram); break;
            case 0x8D6A: case 0x8D43: case 0x90DA: case 0x9147: case 0x935A: case 0x938D: case 0x8D55: ClassicBallCarry.RunHandler(ram, x, prg); break;
            case 0x8EE9: ClassicShot.RunHandler(ram, x, prg); break;
            case 0x96DA: ClassicShot.Steer(ram, x, prg); break;
            case 0xA187: ClassicShot.ClampSpeed(ram, x, prg); break;
            case 0xBA1B: ClassicShot.ChooseSuper(ram, x, prg); break;
            case 0xBB1E: ClassicShot.Aim(ram, x, prg); break;
            case 0xBBEC: ClassicShot.SuperPhysics(ram, x, prg); break;
            case 0xBCE3: ClassicShot.NextSuper(ram, x, prg); break;
            case 0xBDE3: ClassicShot.Animate(ram, x, prg); break;
            case 0x8FC8:
            case 0x905F:
            case 0x8F7B:
            case 0x8FEE: ClassicBallRoll.RunHandler(ram, x, prg); break;
            case 0x9475: ClassicBallMotion.DecayPower(ram); break;
            case 0x949C: ClassicBallMotion.SetVerticalProfile(ram, x, a, prg); break;
            case 0x9867: ClassicBallMotion.ScalePlanarVelocity(ram, x); break;
            case 0xA47D: ClassicBallMotion.SelectPassProfile(ram, x, prg); break;
            case 0xA4D8: ClassicBallMotion.SetPassVerticalVelocity(ram, x, prg); break;
            case 0xF4C1: ClassicUnsignedMath.Divide24By16(ram); break;
            case 0xF5E4: ClassicUnsignedMath.Multiply24By16(ram); break;
            case 0xF691: ClassicTargetGeometry.DirectionToPoint(ram, x, incomingY, prg); break;
            case 0xF67D: ClassicTargetGeometry.DirectionToObject(ram, x, incomingY, prg); break;
            case 0xF96A: ClassicTargetGeometry.FindTarget(ram, x, incomingY, prg); break;
            case 0x9642: ClassicBallMotion.AnimateRoll(ram, x, prg); break;
            case 0x98D3: ClassicBallMotion.PredictFlightTimer(ram, x); break;
            case 0xA2FA: ClassicPassSetup.Initialize(ram, x, prg); break;
            case 0x8E8F: ClassicBallPass.RunHandler(ram, x, prg); break;
            case 0x977B: ClassicBallPass.UpdateSurface(ram, x, prg); break;
            case 0x97B1: ClassicBallPass.UpdateWetTimer(ram, x); break;
            case 0x983F: ClassicBallPass.ClampWetHeight(ram, x, prg); break;
            case 0xAA19: ClassicActionTransition.ApplyPending(ram, x, prg); break;
            case 0xAA14: ClassicActionTransition.ApplyPending(ram, x, prg, ballRules: true); break;
            case 0xAAC8: ClassicActionTransition.UpdateState(ram, x, prg); break;
            case 0xAAC3: ClassicActionTransition.UpdateState(ram, x, prg, ballRules: true); break;
            case 0xAB52: ClassicActionTransition.UpdateBallState(ram, x, prg); break;
            case 0xAB0B: ClassicActionTransition.ApplyBallRequestWithWeather(ram, x, prg); break;
            case 0x9927: ClassicActionTransition.InitializeMovement(ram, x, a); break;
            case 0x994C: ClassicPlanarMotion.SetVelocity(ram, x, prg); break;
            case 0x99EB: ClassicPlanarMotion.SetProfileVelocity(ram, x, a, prg); break;
            case 0x9A7A: ClassicPlanarMotion.ApplyFriction(ram, x, a, prg); break;
            case 0x9CE4: ClassicPlanarMotion.UpdateFacing(ram, x); break;
            case 0x9CF8: ClassicPlanarMotion.UpdateAnimationFacing(ram, x); break;
            case 0x9D19: ClassicPlanarMotion.UpdateAngle(ram, x); break;
            case 0xB7BA: ClassicFieldMotion.FindBounds(ram, x, prg); break;
            case 0xB8AC: ClassicFieldMotion.ApplyBounds(ram, x); break;
            case 0x9F9B: ClassicFieldMotion.AttachHeight(ram, x, prg); break;
            case 0xCDCB: ClassicFieldMotion.PrepareHeight(ram, x, prg); break;
            case 0x9D29: ClassicFieldMotion.FlipAnimation(ram, x); break;
            case 0xE6F0: ClassicTerrain.Sample(ram, x, prg); break;
            case 0xA021: ClassicTerrain.UpdateSurface(ram, x, prg); break;
            case 0xD7F3: ClassicTerrain.Footprint(ram, x); break;
            case 0xCD2F: ClassicTerrain.Land(ram, x, prg); break;
            case 0xA1F7: ClassicPlayerAnimation.SelectSubtype(ram, x, a, incomingY, prg); break;
            case 0xA5A7:
                if ((ram[0x459 + x] & 0x7F) is 9 or 0x0A) ClassicPlayerAnimation.AdvanceBallAction(ram, x, prg);
                else ClassicPlayerAnimation.AdvanceIdleOrMove(ram, x, prg);
                break;
            case 0xC2E4: ClassicSoundEffects.Request(ram, a, prg); break;
            case 0x8C47: ClassicPlayerBallAction.SetCommandFacing(ram, x); break;
            case 0xA00C: ClassicPlayerBallAction.SetTeamFacing(ram, x, prg); break;
            case 0x8296:
            case 0x82B0: ClassicPlayerBallAction.RunHandler(ram, x, prg); break;
            case 0x8200: case 0x827C: case 0x81A7: case 0x838D: case 0x81BA: case 0x81EA: case 0x8215: case 0x825F: case 0x82CA: case 0x8310: case 0x834C: case 0x8363: ClassicPlayerHandlers.RunHandler(ram, x, prg); break;
            case 0x80FA:
            case 0x83F3:
            case 0x844D:
            case 0x84CB: case 0x84D6: case 0x83C1: case 0x83DB:
            case 0x867F: ClassicGroundMovement.RunHandler(ram, x, prg); break;
            case 0x9D65: ClassicPlayerContact.Collide(ram, x, prg); break;
            case 0x9EBF: ClassicPlayerContact.LandOnTeammate(ram, x, prg); break;
            case 0x837D: case 0x84F5: case 0x8721: case 0x87C2: case 0x8A05: case 0x8AC9: case 0x8ADF: case 0x8AE6: case 0x88E1: case 0x87FC: case 0x8835: case 0x84A8: case 0x8709: case 0x86EA: case 0x8A96: case 0x8ABE: case 0x853D: case 0x84E8: case 0x8A58: case 0x8A40: case 0x899A: case 0x89C3: case 0x88A7: case 0x88C5: case 0x890F: case 0x8930: case 0x8943: case 0x8959: ClassicAirMovement.RunHandler(ram, x, prg); break;
            default: throw new ArgumentOutOfRangeException(nameof(entry));
        }
    }

    [SkippableTheory]
    [MemberData(nameof(Entries))]
    public void HelpersMatchRomOnBiasedRandomRam(ushort entry)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var random = new Random(entry);
        byte[] initial = new byte[0x800];
        const int cases = 12000;
        for (int i = 0; i < cases; i++)
        {
            random.NextBytes(initial);
            if (i % 4 != 0) initial[0x58] = 0;
            byte x = (byte)(i % 13);
            initial[0x466] = (byte)(i % 4 == 0 ? 1 : initial[0x466]);
            initial[0x130 + x] = (byte)(i % 3 == 0 ? i % 4 : initial[0x130 + x]);
            if (i % 4 == 0) initial[0x459 + x] = (byte)(0x21 | (i & 0x80));
            if (i % 3 == 0) initial[0x479 + x] &= 0x7F;
            if (i % 5 == 0) initial[0x46C + x] = 1;
            byte a = (byte)i;
            byte[] expected = (byte[])initial.Clone(), actual = (byte[])initial.Clone();
            SubroutineResult result = runner.Call(entry, expected, new CpuRegisters(a, x, (byte)(i >> 8)), 0, 12, 13);
            Assert.False(result.UnknownRead);
            RunCore(entry, actual, x, a, prg, (byte)(i >> 8));
            AssertRam(expected, actual, $"${entry:X4} case {i}, X={x}");
        }
        _output.WriteLine($"${entry:X4}: {cases} original-ROM calls, all non-stack RAM bytes match.");
    }

    [SkippableFact]
    public void HandlerSelectionMatchesOriginalIndirectJumpForAllMovementBytes()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        for (byte x = 0; x <= 12; x++)
        for (int movement = 0; movement < 256; movement++)
        {
            var bus = new NesBus(LocalAssets.Rom!);
            byte[] expected = new byte[0x800];
            expected[0x459 + x] = (byte)movement;
            byte[] actual = (byte[])expected.Clone();
            bus.LoadRam(expected);
            bus.Mapper.SetState(0, 12, 13);
            var cpu = new Cpu6502(bus) { PC = 0x802D, X = x };
            for (int i = 0; i < 8; i++) cpu.Step();
            ushort handler = ClassicActionTransition.ResolveHandler(actual, x, prg);
            Assert.False(bus.UnknownRead);
            Assert.Equal(cpu.PC, handler);
            bus.Ram.CopyTo(expected);
            AssertRam(expected, actual, $"selector X={x}, movement={movement}");
        }
        _output.WriteLine("06:802D: 3328 indirect-jump selections match (13 objects x 256 movement bytes).");
    }

    internal static void AssertRam(byte[] expected, byte[] actual, string context)
    {
        // $0130..$013C is the surface array, despite sharing the CPU stack page.
        // The general comparison below excludes stack writes, but these data bytes
        // must also match for terrain and complete movement handlers.
        Assert.True(expected.AsSpan(0x130, 13).SequenceEqual(actual.AsSpan(0x130, 13)),
            $"{context}: surface bytes $0130..$013C differ.");
        if (expected.AsSpan(0, 0x100).SequenceEqual(actual.AsSpan(0, 0x100)) &&
            expected.AsSpan(0x200).SequenceEqual(actual.AsSpan(0x200))) return;
        for (int i = 0; i < 0x800; i++)
            if (i is not (>= 0x100 and < 0x200) && expected[i] != actual[i])
                Assert.Fail($"{context}: RAM ${i:X4}, ROM={expected[i]:X2}, Core={actual[i]:X2}");
    }
}
