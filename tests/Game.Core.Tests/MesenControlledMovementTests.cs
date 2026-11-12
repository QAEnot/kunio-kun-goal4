using System.Text.Json;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

public class MesenControlledMovementTests(ITestOutputHelper output)
{
    // Core retains these bytes across calls. All other bytes are recorded external match context.
    internal static readonly int[] Owned = {
        0x74, 0x87, 0x94, 0x130,
        0x301, 0x314, 0x327, 0x33A, 0x34D, 0x360, 0x373, 0x386, 0x399,
        0x3E8, 0x3F6, 0x404, 0x412, 0x420, 0x42E, 0x43C, 0x44A,
        0x459, 0x46C, 0x479, 0x486, 0x496, 0x4A3, 0x4B0, 0x4BD,
        0x56C, 0x570, 0x574, 0x578, 0x57C, 0x580, 0x584
    };

    private sealed record Step(int Frame, byte Hold, byte Movement, byte Action, int X, int Y, int Vx, int Vy);
    private static int X(byte[] r) => r[0x301] | r[0x314] << 8 | r[0x327] << 16;
    private static int Y(byte[] r) => r[0x33A] | r[0x34D] << 8 | r[0x360] << 16;

    [SkippableFact]
    public void RecordedInputMovesPersistentPlayerThenStopsAfterRelease()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        string[] paths = LocalAssets.TraceFiles().Where(p => Path.GetFileName(p).StartsWith("b2-field-") &&
            Path.GetFileName(p).Contains("-release-") && File.Exists(p + ".scenario.txt")).ToArray();
        Skip.If(paths.Length < 2, "Two private B2 move/release captures are required.");
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        var reports = new List<object>();
        foreach (string path in paths)
        {
            byte[] truth = CaptureStart.Load(CaptureStart.PathFor(path)).Ram;
            byte[] core = (byte[])truth.Clone();
            bool armed = false, active = false;
            ushort returnPc = 0, entry = 0;
            byte returnSp = 0;
            var steps = new List<Step>();
            int verified = 0;
            int? externalTransitionFrame = null;
            foreach (TraceExec row in TraceReader.Read(path))
            {
                // The diagonal recording eventually encounters an external object
                // interaction after stopping. Preserve that boundary as evidence;
                // do not import its movement change into the retained Core state.
                if (armed && !active && row.Pc == 0x9E7C && row.PrgOffset == 0x19E7C &&
                    row.Writes.Any(w => w.Address == 0x459 && w.Value == 0x3C))
                {
                    externalTransitionFrame = row.Frame;
                    break;
                }
                if (active && row.Pc == returnPc && row.S == returnSp)
                {
                    foreach (int address in Owned)
                        Assert.True(truth[address] == core[address],
                            $"{Path.GetFileName(path)} ${entry:X4} frame {row.Frame}: RAM ${address:X4}, ROM={truth[address]:X2}, Core={core[address]:X2}");
                    if (entry is 0x80FA or 0x83F3)
                        steps.Add(new Step(row.Frame, core[4], (byte)(core[0x459] & 0x7F), core[0x479],
                            X(core), Y(core), unchecked((short)(core[0x3E8] | core[0x3F6] << 8)),
                            unchecked((short)(core[0x404] | core[0x412] << 8))));
                    for (int i = 0; i < core.Length; i++)
                        if (!Owned.Contains(i)) core[i] = truth[i];
                    active = false;
                    verified++;
                }
                bool route = row.Pc == 0xB4C9 && row.PrgOffset == 0x134C9 && row.X == 0;
                bool selected = row.X == 0 && row.PrgOffset == 0x10000 + row.Pc &&
                    row.Pc is 0xAA19 or 0x80FA or 0x83F3 or 0xAAC8;
                if (!active && (route || (armed && selected)))
                {
                    if (!armed) { truth.CopyTo(core, 0); armed = true; }
                    entry = row.Pc;
                    returnPc = (ushort)((truth[0x100 | ((row.S + 1) & 255)] |
                        truth[0x100 | ((row.S + 2) & 255)] << 8) + 1);
                    returnSp = unchecked((byte)(row.S + 2));
                    if (route) ClassicPadRouter.Route(core, 0, prg);
                    else
                    {
                        if (entry is 0x80FA or 0x83F3)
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
                        if (armed && Owned.Contains(address))
                            Assert.True(core[address] == write.Value,
                                $"Unported writer ${row.Pc:X4}, frame {row.Frame}, RAM ${address:X4}: {core[address]:X2}->{write.Value:X2}");
                        else core[address] = write.Value;
                    }
                }
            }
            Assert.True(steps.Count >= 12);
            Assert.Equal(1, steps[0].Movement);
            Assert.Contains(steps, s => s.Movement == 0x20 && s.Hold != 0 && (s.Vx != 0 || s.Vy != 0));
            Assert.Contains(steps, s => s.X != steps[0].X || s.Y != steps[0].Y);
            Assert.All(steps.TakeLast(3), s => {
                Assert.Equal(1, s.Movement); Assert.Equal(0, s.Hold);
                Assert.Equal(0, s.Vx); Assert.Equal(0, s.Vy);
                Assert.Equal(steps[^1].X, s.X); Assert.Equal(steps[^1].Y, s.Y);
            });
            output.WriteLine($"{Path.GetFileName(path)}: {verified} persistent calls, {steps.Count} movement steps, idle/move/release/stop match.");
            reports.Add(new { file = Path.GetFileName(path), verified, steps, externalTransitionFrame,
                truncated = active ? 1 : 0 });
        }
        if (Environment.GetEnvironmentVariable("KUNIO_CONTROLLED_REPORT") is { Length: > 0 } report)
            File.WriteAllText(report, JsonSerializer.Serialize(new { reports, owned = Owned,
                limits = "Persistent P1 state; recorded external match context and scheduling, not an autonomous whole match."
            }, new JsonSerializerOptions { WriteIndented = true }));
    }
}
