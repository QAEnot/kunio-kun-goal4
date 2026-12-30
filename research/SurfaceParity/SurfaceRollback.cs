using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Client.Rollback;
using Kunio.Game.Net.Messages;
using Kunio.Game.Net.Simulation;

internal static class SurfaceRollback
{
    // One side uses six pads. Delayed authoritative frames correct predicted
    // teammate motion. The other side uses Hard throughout.
    public static void Check(ClassicPrgRom rom, FieldSurface surface, int fps)
    {
        bool rain = surface == FieldSurface.Grass;
        var config = new MatchConfig(6, 0, team0: 1, team1: 8, halfSeconds: 120, botSpeed: BotSpeed.Hard,
            surface: surface, humidity: rain ? 100 : 0, rain: rain ? 4 : 0, wind: surface == FieldSurface.Sand ? 4 : 0,
            simulationFps: fps, goalReplays: false);
        ClassicNetMatch Create() => ClassicNetMatch.Create(rom, config, 31700);
        var server = Create();
        var client = new RollbackSession(Create(), 1);
        const int steps = 1200, delay = 3;
        var inputs = new ConfirmedStep[steps];
        var hashes = new ulong[steps];
        int checkedSteps = 0, changes = 0;
        client.StepConfirmed += (step, hash) =>
        {
            if (step != checkedSteps++ || hashes[step] != hash)
                throw new InvalidDataException($"{surface} at {fps} Hz diverged at {step}");
        };
        for (int tick = 0; tick < steps + delay; tick++)
        {
            if (tick >= delay) client.OnConfirmed(tick - delay, inputs[tick - delay]);
            if (tick >= steps) continue;
            var pads = new byte[12];
            for (int i = 0; i < pads.Length; i += 2)
                pads[i] = (byte)(tick % 23 == 0 ? 0x80 : 1 << ((tick / 11 + i) % 4));
            inputs[tick] = new ConfirmedStep(pads);
            byte previous = server.Match.Ram[0x5EC];
            server.Step(pads);
            if (previous != server.Match.Ram[0x5EC]) changes++;
            hashes[tick] = server.Hash();
            client.AddLocalInput(pads[0]);
            if (!client.TryAdvance()) throw new InvalidDataException("Unexpected stall");
        }
        if (checkedSteps != steps || client.Rollbacks == 0 || client.Resyncs != 0 ||
            server.Hash() != client.Match.Hash() || (surface != FieldSurface.Ground && changes < 2))
            throw new InvalidDataException($"Incomplete check for {surface} at {fps} Hz, slot changes={changes}");
        Console.WriteLine($"{surface} {fps} Hz checked={checkedSteps} rollbacks={client.Rollbacks} slot changes={changes}");
    }
}
