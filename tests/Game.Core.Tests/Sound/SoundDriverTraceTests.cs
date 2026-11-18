using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

/// <summary>
/// The sound driver against real Mesen captures: every request (00:8006 called from the main program)
/// and every frame update (07:C308 in the NMI) of a trace is applied to Core's copy of the driver RAM in
/// trace order, and $0700..$07E6 must equal the recording before every update.
/// </summary>
public class SoundDriverTraceTests(ITestOutputHelper output)
{
    [SkippableFact]
    public void DriverFollowsRecordedTraces()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        byte[] raw = LocalAssets.Rom!.Prg;
        string events = Path.Combine(LocalAssets.TracesDirectory, "events");
        string[] paths = LocalAssets.TraceFiles()
            .Concat(Directory.Exists(events) ? Directory.EnumerateFiles(events, "b5-*.csv") : Array.Empty<string>())
            .Where(p => !p.EndsWith(".input.csv") && !p.EndsWith(".ports.csv") && File.Exists(CaptureStart.PathFor(p)) && Finished(p))
            .Distinct().OrderBy(p => p, StringComparer.Ordinal).ToArray();
        Skip.If(paths.Length == 0, "No private captures.");
        long updates = 0, requests = 0, skipped = 0;
        foreach (string path in paths)
        {
            byte[] truth = CaptureStart.Load(CaptureStart.PathFor(path)).Ram;
            byte[]? sound = null;
            int depth = 0; bool ending = false;
            (byte A, ushort Return, byte S)? open = null;
            foreach (TraceExec row in TraceReader.Read(path))
            {
                if (ending) { depth--; ending = false; }
                if (row.Pc is 0xFFF1 or 0xFFF7) depth++;
                bool interrupt = depth > 0;
                if (interrupt && row.PrgOffset is int o && (raw[o] == 0x40 || (row.Pc == 0xFBDE && raw[o] == 0x60))) ending = true;
                if (!interrupt && open is { } r && row.Pc == r.Return && row.S == r.S)
                {
                    if (sound is not null) Apply(truth, sound, s => ClassicSoundDriver.Request(s, prg, r.A));
                    requests++;
                    open = null;
                }
                if (!interrupt && open is null && row.Pc == 0x8006 && row.PrgOffset == 0x0006)
                {
                    ushort ret = (ushort)((truth[0x100 | ((row.S + 1) & 0xFF)] | truth[0x100 | ((row.S + 2) & 0xFF)] << 8) + 1);
                    open = (row.A, ret, unchecked((byte)(row.S + 2)));
                    sound ??= truth.AsSpan(0x700, 0xE7).ToArray();
                }
                if (interrupt && row.Pc == 0xC308 && row.PrgOffset == 0x1C308)
                {
                    sound ??= truth.AsSpan(0x700, 0xE7).ToArray();
                    if (open is not null && truth[0x7E5] < 0x80) { skipped++; }   // 8006 in progress: 8183 returns at once
                    else
                    {
                        if (open is null)
                            for (int i = 0; i < sound.Length; i++)
                                Assert.True(sound[i] == truth[0x700 + i], $"{Path.GetFileName(path)} frame {row.Frame}: ${0x700 + i:X4} Mesen={truth[0x700 + i]:X2} Core={sound[i]:X2} ({updates} updates, {requests} requests checked)");
                        Apply(truth, sound, s => ClassicSoundDriver.Update(s, prg));
                        updates++;
                    }
                }
                foreach (BusWrite w in row.Writes) if (w.Address < 0x2000) truth[w.Address & 0x7FF] = w.Value;
            }
        }
        output.WriteLine($"{paths.Length} captures: {updates} driver updates and {requests} requests followed; all $0700..$07E6 equal before every update ({skipped} NMIs during a request).");
    }

    // A capture still being written (no stop reason in its metadata yet) is skipped.
    private static bool Finished(string path)
    {
        try { return File.ReadAllText(path + ".meta.txt").Contains("stop_reason="); }
        catch (IOException) { return false; }
    }

    // The driver reads only its own RAM and $00..$03 scratch; the rest comes from the recording.
    private static void Apply(byte[] truth, byte[] sound, SpanAction run)
    {
        byte[] work = (byte[])truth.Clone();
        sound.CopyTo(work, 0x700);
        run(work);
        Array.Copy(work, 0x700, sound, 0, sound.Length);
    }

    private delegate void SpanAction(Span<byte> ram);
}
