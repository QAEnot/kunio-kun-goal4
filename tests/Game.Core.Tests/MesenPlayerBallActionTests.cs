using System.Text.Json;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

public class MesenPlayerBallActionTests(ITestOutputHelper output)
{
    [SkippableTheory]
    [InlineData("a", (byte)0x0A, (byte)4)]
    [InlineData("b", (byte)9, (byte)5)]
    public void PersistentPlayerInputProducesAndConsumesBallRequest(string button, byte action, byte request)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        string[] paths = LocalAssets.TraceFiles().Where(p => Path.GetFileName(p).StartsWith($"b3-field-{button}-") &&
            File.Exists(p + ".scenario.txt")).ToArray();
        Skip.If(paths.Length == 0, $"No private B3 {button} capture.");
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        // P1, its ball request and the ball itself are owned by Core from the first routed step:
        // the carried ball (03 + B217 contact search), the pass launch (04) and the roll (07).
        var owned = MesenControlledMovementTests.Owned.Append(0x485).ToHashSet();
        foreach (int address in MesenControlledMovementTests.Owned.Where(a => a < 0x4CA && a >= 0x74 && a is not (0x485 or 0x486)))
            owned.Add(address + 12);
        owned.UnionWith(new[] { 0x524, 0x4D6, 0x4F0, 0x4C9, 0x50D, 0x50F, 0x510, 0x512, 0x525, 0x51B, 0x51C, 0x51D, 0x51E });
        foreach (string path in paths)
        {
            byte[] truth = CaptureStart.Load(CaptureStart.PathFor(path)).Ram;
            byte[] core = (byte[])truth.Clone();
            bool armed = false, active = false, consumed = false, launched = false;
            ushort returnPc = 0, entry = 0;
            byte returnSp = 0, beforeRequest = 0;
            int verified = 0, handlerCalls = 0, rollSteps = 0, carrySteps = 0, carrierChecks = 0, shotSteps = 0;
            var trajectory = new List<object>();
            var borrowed = new Dictionary<int, byte>();
            int acceptedX = 0, acceptedY = 0;
            object? launch = null;
            bool started = false, produced = false;
            var timeline = new List<object>();
            foreach (TraceExec row in TraceReader.Read(path))
            {
                if (active && row.Pc == returnPc && row.S == returnSp)
                {
                    Assert.True(borrowed.Count == 0, $"{button}: bank-03 temporary writes not restored: {string.Join(",", borrowed.Keys.Select(k => $"${k:X4}"))}");
                    foreach (int address in owned)
                        Assert.True(truth[address] == core[address],
                            $"{button} ${entry:X4} return frame {row.Frame}: RAM ${address:X4} ROM={truth[address]:X2} Core={core[address]:X2}");
                    verified++;
                    if (entry is 0x8296 or 0x82B0)
                    {
                        handlerCalls++;
                        started |= (core[0x459] & 0x7F) == action;
                        produced |= core[0x485] == request;
                        timeline.Add(new { row.Frame, movement = core[0x459], ballRequest = core[0x485],
                            animationFrame = core[0x94], animationTimer = core[0x87] });
                    }
                    if (entry == 0xAB0B && beforeRequest < 0x80)
                    {
                        Assert.Equal(request, beforeRequest);
                        Assert.Equal(request, core[0x465]);
                        Assert.Equal(truth[0x465], core[0x465]);
                        Assert.Equal(0xFF, core[0x485]);
                        consumed = true;
                        acceptedX = BallX(core); acceptedY = BallY(core);
                    }
                    if (entry == 0x8E8F)
                    {
                        Assert.True(consumed);
                        Assert.Equal(7, core[0x465]); // this fixture selects a flat pass
                        Assert.True((core[0x3F4] | core[0x402] | core[0x410] | core[0x41E]) != 0);
                        Assert.True(BallX(core) != acceptedX || BallY(core) != acceptedY);
                        launched = true;
                        launch = new { row.Frame, acceptedX, acceptedY, x = BallX(core), y = BallY(core),
                            vx = unchecked((short)(core[0x3F4] | core[0x402] << 8)),
                            vy = unchecked((short)(core[0x410] | core[0x41E] << 8)), nextMovement = core[0x465] };
                    }
                    if (entry == 0x8EE9)
                    {
                        shotSteps++;
                        trajectory.Add(new { row.Frame, movement = core[0x465], super = core[0x50F], power = core[0x4F0], x = BallX(core), y = BallY(core),
                            z = core[0x392] | core[0x3A5] << 8,
                            vx = unchecked((short)(core[0x3F4] | core[0x402] << 8)),
                            vy = unchecked((short)(core[0x410] | core[0x41E] << 8)),
                            vz = unchecked((short)(core[0x42C] | core[0x43A] << 8)) });
                    }
                    if (entry is 0x8FEE or 0x8FC8 or 0x8F7B)
                    {
                        rollSteps++;
                        trajectory.Add(new { row.Frame, movement = core[0x465], owner = core[0x4D6], x = BallX(core), y = BallY(core),
                            vx = unchecked((short)(core[0x3F4] | core[0x402] << 8)),
                            vy = unchecked((short)(core[0x410] | core[0x41E] << 8)) });
                    }
                    for (int i = 0; i < core.Length; i++) if (!owned.Contains(i)) core[i] = truth[i];
                    active = false;
                }
                bool route = row.Pc == 0xB4B2 && row.PrgOffset == 0x134B2;
                bool playerCall = row.X == 0 && row.PrgOffset == 0x10000 + row.Pc &&
                    row.Pc is 0xAA19 or 0xAAC8 or 0x80FA or 0x83F3 or 0x8296 or 0x82B0;
                bool ballCall = row.X == 12 && row.Pc is 0xAB0B or 0xAB52 or 0x8D6A or 0xB217 && row.PrgOffset == 0x10000 + row.Pc;
                bool passCall = consumed && row.X == 12 && row.Pc == 0x8E8F && row.PrgOffset == 0x18E8F;
                bool rollCall = launched && row.X == 12 && row.Pc is 0x8FEE or 0x8FC8 or 0x8F7B && row.PrgOffset == 0x10000 + row.Pc;
                bool shotCall = consumed && row.X == 12 && row.Pc == 0x8EE9 && row.PrgOffset == 0x18EE9;
                if (!active && (route || (armed && (playerCall || ballCall || passCall || rollCall || shotCall))))
                {
                    if (!armed) { truth.CopyTo(core, 0); armed = true; }
                    Assert.True(borrowed.Count == 0, $"{button}: Core call ${row.Pc:X4} started during a bank-03 temporary replacement.");
                    entry = row.Pc; beforeRequest = core[0x485];
                    returnPc = (ushort)((truth[0x100 | ((row.S + 1) & 255)] |
                        truth[0x100 | ((row.S + 2) & 255)] << 8) + 1);
                    returnSp = unchecked((byte)(row.S + 2));
                    if (route) ClassicInputDispatcher.Route(core, prg);
                    else if (shotCall)
                    {
                        Assert.Equal(entry, ClassicBallPass.ResolveHandler(core, 12, prg));
                        ClassicShot.RunHandler(core, 12, prg);
                    }
                    else if (rollCall)
                    {
                        Assert.Equal(entry, ClassicBallPass.ResolveHandler(core, 12, prg));
                        ClassicBallRoll.RunHandler(core, 12, prg);
                    }
                    else if (passCall)
                    {
                        Assert.Equal(entry, ClassicBallPass.ResolveHandler(core, 12, prg));
                        ClassicBallPass.RunHandler(core, 12, prg);
                    }
                    else if (ballCall)
                    {
                        if (entry == 0xAB0B) ClassicActionTransition.ApplyBallRequestWithWeather(core, 12, prg);
                        else if (entry == 0xAB52) ClassicActionTransition.UpdateBallState(core, 12, prg);
                        else if (entry == 0xB217) { ClassicBallCollision.FindCarrierContact(core, 12, prg); carrierChecks++; }
                        else
                        {
                            Assert.Equal(entry, ClassicBallPass.ResolveHandler(core, 12, prg));
                            ClassicBallCarry.RunHandler(core, 12, prg); carrySteps++;
                        }
                    }
                    else
                    {
                        if (entry is 0x80FA or 0x83F3 or 0x8296 or 0x82B0)
                            Assert.Equal(entry, ClassicActionTransition.ResolveHandler(core, 0, prg));
                        ClassicActionMotionTests.RunCore(entry, core, 0, row.A, prg, row.Y);
                    }
                    active = true;
                }
                foreach (BusWrite write in row.Writes)
                {
                    if (write.Address >= 0x2000) continue;
                    int address = write.Address & 0x7FF;
                    truth[address] = write.Value;
                    if (!active)
                    {
                        if (armed && owned.Contains(address) && row.PrgOffset is >= 0xC000 and < 0x10000)
                        {
                            // Source bank 03 (A5E0..A610) temporarily replaces ball X/owner and restores them.
                            if (!borrowed.ContainsKey(address)) borrowed[address] = core[address];
                            core[address] = write.Value;
                            if (write.Value == borrowed[address]) borrowed.Remove(address);
                        }
                        else if (armed && owned.Contains(address))
                            Assert.True(core[address] == write.Value,
                                $"{button} unported writer ${row.Pc:X4}, frame {row.Frame}, RAM ${address:X4}: {core[address]:X2}->{write.Value:X2}");
                        else core[address] = write.Value;
                    }
                }
            }
            Assert.True(started && produced && consumed);
            Assert.Equal(request == 4, launched);
            if (launched) Assert.True(rollSteps >= 2, $"Only {rollSteps} retained rolling steps.");
            if (request == 5) Assert.True(shotSteps >= 2, $"Only {shotSteps} retained shot steps.");
            Assert.True(carrySteps >= 5 && carrierChecks >= 5, $"{carrySteps} carry steps, {carrierChecks} carrier checks.");
            Assert.True(handlerCalls >= 3);
            output.WriteLine($"{Path.GetFileName(path)}: {verified} persistent calls, {handlerCalls} action-handler calls, request ${request:X2} produced and consumed, {carrySteps} carried-ball steps, {carrierChecks} carrier contact searches, {rollSteps} rolling steps, {shotSteps} shot steps.");
            if (Environment.GetEnvironmentVariable("KUNIO_PLAYER_ACTION_REPORT") is { Length: > 0 } report)
                File.WriteAllText(report + $"-{button}.json", JsonSerializer.Serialize(new { file = Path.GetFileName(path),
                    verified, handlerCalls, request, launched, launch, carrySteps, carrierChecks, rollSteps, shotSteps, trajectory, timeline,
                    limits = "Persistent P1, ball request, owner and ball fields from the first routed step: carried ball 03 with B217 contact search, request acceptance, complete 04 launch and every later rolling 07 step (A), or every shot 05 step (B). External players/match/scheduling/sound-driver state."
                }, new JsonSerializerOptions { WriteIndented = true }));
        }
    }

    private static int BallX(byte[] ram) => ram[0x30D] | ram[0x320] << 8 | ram[0x333] << 16;
    private static int BallY(byte[] ram) => ram[0x346] | ram[0x359] << 8 | ram[0x36C] << 16;
}
