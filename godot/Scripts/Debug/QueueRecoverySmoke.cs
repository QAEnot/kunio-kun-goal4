using System;
using System.Collections.Generic;
using System.Linq;
using Kunio.Client.Video;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;

namespace Kunio.Client.Debug;

// Invoked by the opt-in display smoke only. The reference consumes every picture
// immediately. The other source sees idle callbacks and repeated overloads.
internal static class QueueRecoverySmoke
{
    // A spare host callback around the first audio tick can show an extra
    // endpoint. Check the texture contents again after trim and buffer swaps.
    internal static void CheckIdle(PpuFrameSource direct, PpuFrameSource staged, int nextStep, int fps, bool after)
    {
        byte[] pads = new byte[4], expected = [], actual = [], colours = new byte[PpuFrameSource.ExtraColours];
        var expectedWrites = new List<int>();
        var actualWrites = new List<int>();
        var writes = new List<int>();
        int count = fps == 60 ? 7 : 4;
        var endpoints = new List<byte[]>();
        for (int n = 0; n < count; n++)
        {
            direct.Step(pads);
            staged.StepNetwork(pads, nextStep++, 0, 1, [1, 2, 3, 4], 0);
            while (direct.TryTake(ref expected, writes, null)) expectedWrites.AddRange(writes);
            endpoints.Add((byte[])expected.Clone());
        }
        int queued = staged.Queued;
        int left = 4;
        foreach (int due in after ? new[] { 1, 0, 1, 1 } : new[] { 0, 1, 1, 1 })
        {
            int dropped = staged.TrimNetworkBurst(due, writes, spareAfterTick: true);
            if (due != 0)
            {
                if (!staged.ConsumeFrame(writes)) throw new InvalidOperationException("Missing tick after idle display");
                actualWrites.AddRange(writes);
            }
            if (!staged.PresentFrame(ref actual, colours, recovering: dropped != 0, idleNetworkTick: due == 0) ||
                staged.Previewing != (left == 4) || staged.PresentedStep != nextStep - left ||
                !actual.AsSpan().SequenceEqual(endpoints[^left]))
                throw new InvalidOperationException($"Network recovery picture at {fps} Hz, {left} left, spare after={after}");
            if (due == 0 && staged.PresentFrame(ref actual, colours, idleNetworkTick: true))
                throw new InvalidOperationException("Repeated network endpoint");
            left--;
        }
        if (staged.Queued + staged.WaitingForDisplay != 0 || !actualWrites.SequenceEqual(expectedWrites))
            throw new InvalidOperationException($"Network idle recovery audio at {fps} Hz");
        Godot.GD.Print($"KUNIO NETWORK IDLE fps={fps} after={after} queued={queued} shown=4 writes={actualWrites.Count}");
    }

    internal static void Check(ClassicPrgRom rom, byte[] chr)
    {
        var config = new MatchConfig(1, 1, simulationFps: 20, viewRule: ClassicViewRule.Fill, goalReplays: false);
        var start = MatchStarter.Start(config, rom, 7);
        var game = start.Match(rom, MatchRules.ForNetplay(config));
        game.ViewRule = config.ViewRule;
        PpuFrameSource Source() => new(rom, chr, start.Ram, config.ViewRule)
            { Rules = game.Rules, Teams = start.Teams, SmoothMotion = true, SmoothCamera = true };
        // Compare bounded fast-forward with draining once. Include inter-step
        // APU writes and a final carry after the last produced picture.
        using (var baseline = Source())
        using (var skip = Source())
        {
            var all = new List<int>();
            var streamed = new List<int>();
            var input = new byte[4];
            for (int i = 0; i < 24; i++)
            {
                baseline.Step(input);
                skip.FastForwardStep(input, streamed);
                if (skip.Queued != 0) throw new InvalidOperationException("Fast-forward retained a frame");
                baseline.WriteApu(0x4000, (byte)i);
                skip.WriteApu(0x4000, (byte)i);
            }
            baseline.DropQueued(all);
            skip.DropQueued(streamed);
            if (all.Count == 0 || !all.SequenceEqual(streamed) || !baseline.Ram.SequenceEqual(skip.Ram) ||
                !baseline.ApuRegisters.SequenceEqual(skip.ApuRegisters))
                throw new InvalidOperationException("Fast-forward changed the APU stream or match state");
        }
        using var reference = Source();
        using var queue = Source();
        reference.ObserveAudio();
        queue.ObserveAudio();
        var pads = new byte[4];
        var writes = new List<int>();
        var expected = new List<int>();
        var actual = new List<int>();
        byte[] raw = [], shown = [], palette = new byte[PpuFrameSource.ExtraColours];
        int step = 0, trims = 0, peak = 0;
        long last = -1;
        bool stadium = false, returned = false;

        void Display(int due)
        {
            peak = Math.Max(peak, queue.Queued);
            int dropped = queue.TrimNetworkBurst(due, writes);
            if (dropped != 0) trims++;
            for (int n = 0; n < due && queue.ConsumeFrame(writes); n++) actual.AddRange(writes);
            if (dropped != 0 && queue.Queued != 2) throw new InvalidOperationException("Burst tail");
            if (!queue.PresentFrame(ref shown, palette, recovering: dropped != 0, idleNetworkTick: due == 0)) return;
            if (queue.PresentedStep < last) throw new InvalidOperationException("Stale network picture");
            last = queue.PresentedStep;
            stadium |= queue.TakenStadium;
            returned |= stadium && queue.TakenField;
        }

        void Advance(byte pad, int due)
        {
            pads[0] = pads[1] = pad;
            byte[] snapshot = game.SaveState();
            reference.LoadSnapshot(snapshot, step);
            queue.LoadSnapshot(snapshot, step);
            reference.Step(pads, step, step);
            queue.Step(pads, step, step);
            game.Step(pads);
            while (reference.TryTake(ref raw, writes, null)) expected.AddRange(writes);
            Display(due);
            step++;
        }

        // Start, force a backlog longer than the 18-picture selection window,
        // resize through a pause and resume with the pause owner's button.
        var sample = new ClassicMatchState(game.Ram);
        while (sample.Subscreen != 2 && step < 160) Advance((byte)(step % 8 == 0 ? 0x80 : 0), 3);
        for (int n = 0; n < 20; n++) Advance(0, n < 10 ? 3 : 0);
        Advance(0x10, 4);
        if (!queue.Paused) throw new InvalidOperationException("Pause missing during burst");
        queue.SetCanvas(480, 270);
        reference.SetCanvas(480, 270);
        Advance(0, 0);
        Advance(0, 1);
        Advance(0x10, 2);
        while (queue.Paused && step < 340) Advance(0, step % 5);
        if (queue.Paused || queue.TakenWidth != 480) throw new InvalidOperationException("Resume or resize failed");

        // Cross both cuts while the queue is under pressure.
        for (int n = 0; n < 180 && (sample.Subscreen != 2 || sample.Held || (sample.Flags & 0x40) != 0); n++)
            Advance((byte)(n % 8 == 0 ? 0x80 : 0), n % 5);
        byte[] goal = game.SaveState();
        var goalState = new ClassicMatchState(goal);
        var field = new ClassicFieldEditor(goal.AsSpan(0, ClassicMatch.StateSize));
        field.SetX(ClassicFieldState.BallIndex, 0x300 | (byte)goalState.Fields.Ball.X);
        ClassicBallBounds.Goal(goal.AsSpan(0, ClassicMatch.StateSize), ClassicFieldState.BallIndex, rom);
        if (goalState.LeftBcd != sample.LeftBcd + 1) throw new InvalidOperationException("No legal goal in recovery fixture");
        game.LoadState(goal);
        for (int n = 0; n < 320 && !returned; n++) Advance(0, n % 5);
        for (int n = 0; n < 8; n++) Display(1);
        int pixels = reference.TakenWidth * reference.TakenHeight;
        if (!returned || peak <= 18 || trims < 2 || last != step - 1 || queue.Queued + queue.WaitingForDisplay != 0 ||
            !expected.SequenceEqual(actual) || !reference.ApuRegisters.SequenceEqual(queue.ApuRegisters) ||
            !raw.AsSpan(0, pixels).SequenceEqual(shown.AsSpan(0, pixels)))
            throw new InvalidOperationException($"Queue recovery failed at {step}, last {last}, stadium {stadium}, return {returned}, audio {actual.Count}/{expected.Count}");
        Godot.GD.Print($"KUNIO QUEUE RECOVERY steps={step} peak={peak} trims={trims} writes={actual.Count} pause resize goal return OK");
    }
}
