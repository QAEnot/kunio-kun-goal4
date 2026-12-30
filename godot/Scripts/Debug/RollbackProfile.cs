using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Godot;
using Kunio.Client.Net;
using Kunio.Client.Video;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Client.Rollback;
using Kunio.Game.Net.Messages;
using Kunio.Game.Net.Simulation;

namespace Kunio.Client.Debug;

// Same seed, input changes and confirmation schedule on every run. Compare
// per-phase work without transport jitter, a GPU or a physical audio device.
internal static class RollbackProfile
{
    internal static void Run(ClassicPrgRom rom, byte[] chr)
    {
        foreach (int fps in new[] { 20, 30 }) Measure(rom, chr, fps);
    }

    private static void Measure(ClassicPrgRom rom, byte[] chr, int fps)
    {
        const int depth = 3, warmup = 12, batches = 120;
        var config = new MatchConfig(6, 6, simulationFps: fps, viewRule: ClassicViewRule.Wide, goalReplays: true);
        var server = ClassicNetMatch.Create(rom, config, 0x2468);
        var tap = new TappedNetMatch(ClassicNetMatch.Create(rom, config, 0x2468));
        var session = new RollbackSession(tap, 0);
        var audio = new AudioRollback(MatchRate.FramesPerStep(fps));
        tap.Audio = audio;
        using var field = new PpuFrameSource(rom, chr, tap.Inner.Match.Ram, config.ViewRule)
        {
            Rules = MatchRules.ForNetplay(config), Teams = server.Match.Teams,
            SmoothCamera = true, SmoothMotion = true
        };
        field.LoadSnapshot(tap.Inner.SaveState());
        field.SetApuRegisters(tap.Inner.Match.Apu.Registers);
        field.ObserveAudio();
        field.AudioQueued = audio.Queued;
        var picture = new NetPictureSteps(tap, field, audio, 0);
        var advance = new PhaseTiming();
        var live = new PhaseTiming();
        var correct = new PhaseTiming();
        var quiet = new PhaseTiming();
        var words = new List<int>();
        var confirmations = new ConfirmedStep[depth];
        byte[] inputs = new byte[12], pixels = [];
        ulong frames = 0, writes = 0;
        int pictures = 0, playing = 0;
        for (int batch = 0; batch < warmup + batches; batch++)
        {
            bool sample = batch >= warmup;
            int first = session.Present;
            for (int i = 0; i < depth; i++)
            {
                int step = first + i;
                Array.Fill(inputs, (byte)(step % 4 == 0 ? 0x40 : 0));
                inputs[0] |= (byte)(step % 2 == 0 ? 1 : 5);
                confirmations[i] = new ConfirmedStep(inputs);
                server.Step(inputs);
                if (new ClassicMatchState(server.Match.Ram).OnField) playing++;
                if (sample) advance.Start();
                if (!session.TryAdvance()) throw new InvalidOperationException("Stalled prediction");
                if (sample) advance.Stop();
                if (sample) live.Start();
                picture.DrawNewSteps(session, step);
                if (sample) live.Stop();
                if (field.Queued == 0) throw new InvalidOperationException($"Missing picture at {fps}/{step}");
                while (field.TryTake(ref pixels, words, null))
                {
                    frames = unchecked(frames * 31 + ClassicMatch.Hash(pixels.AsSpan(0, field.TakenWidth * field.TakenHeight)));
                    writes = unchecked(writes * 31 + ClassicMatch.Hash(MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(words))));
                    pictures++;
                }
            }

            var message = new Confirmed(first, confirmations);
            if (sample) correct.Start();
            session.OnConfirmed(message);
            if (sample) correct.Stop();
            if (sample) quiet.Start();
            picture.DrawNewSteps(session, session.Present);
            if (sample) quiet.Stop();
            if (field.Queued != 0 || server.Hash() != tap.Hash() ||
                !server.Match.Apu.Registers.AsSpan().SequenceEqual(tap.Inner.Match.Apu.Registers))
                throw new InvalidOperationException($"Rollback mismatch at {fps}/{first}");
        }
        if (playing == 0 || pictures == 0 || session.ResimulatedSteps != (batches + warmup) * depth)
            throw new InvalidOperationException($"Invalid rollback workload {playing}/{pictures}/{session.ResimulatedSteps}");
        GD.Print($"KUNIO ROLLBACK fps={fps} steps={session.Present} replayed={session.ResimulatedSteps} field={playing} " +
            $"pictures={pictures} state={server.Hash():X16} pixels={frames:X16} writes={writes:X16} {audio.Summary}");
        GD.Print(advance.Summary($"predict-{fps}"));
        GD.Print(live.Summary($"draw-{fps}"));
        GD.Print(correct.Summary($"resimulate-{fps}"));
        GD.Print(quiet.Summary($"redraw-{fps}"));
    }
}
