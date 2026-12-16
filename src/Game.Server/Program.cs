using Kunio.Game.Content;
using Kunio.Game.Core;

// Dedicated server entry point: host (E5.l, NETPLAY.md §11) runs a netplay room; probe checks a running server; replay and play
// run matches headless to check determinism.
if (args.Length >= 1 && args[0] == "host") return Kunio.Game.Server.HostCommand.Execute(args[1..], Console.Out, Console.Error);
if (args.Length >= 1 && args[0] == "probe") return Kunio.Game.Server.ProbeCommand.Execute(args[1..], Console.Out, Console.Error);
if (args.Length >= 1 && args[0] == "admin") return Kunio.Game.Server.AdminCli.Execute(args[1..], Console.Out, Console.Error);   // E29.j
if (args.Length == 3 && args[0] == "replay") return Replay(args[1], args[2]);
if (args.Length >= 1 && args[0] == "play") return Kunio.Game.Server.ServerPlay.Execute(args[1..], Console.Out, Console.Error);
Console.Error.WriteLine("Usage: Kunio.Game.Server host [--port N] [--key-file key.txt] [--allow allow.txt] [--pack packs/classic] ... (host --help)");
Console.Error.WriteLine("       Kunio.Game.Server probe [--host 127.0.0.1] [--port N] --key-file key.txt [--pack dir] (probe --help)");
Console.Error.WriteLine("       Kunio.Game.Server admin [--port 7780] [--config server.conf] [--json] <command> (admin --help)");
Console.Error.WriteLine("       Kunio.Game.Server replay <rom.nes> <replay.knrp>");
Console.Error.WriteLine("       Kunio.Game.Server play <rom.nes> --team0 N --team1 N --mode M --humans H --seed S [--steps N] --out match.knrp");
return 2;

static int Replay(string romPath, string replayPath)
{
    ClassicRomImage rom = ClassicRomImage.Load(romPath);
    ClassicReplay replay = ClassicReplay.Deserialize(File.ReadAllBytes(replayPath));
    if (!replay.RomSha256.SequenceEqual(Convert.FromHexString(rom.Sha256)))
    {
        Console.Error.WriteLine("The replay was recorded with a different ROM image.");
        return 1;
    }
    try
    {
        int mismatch = replay.Verify(rom.Prg, out ulong hash);
        Console.WriteLine($"{replay.Pads.Count} steps, {replay.Checkpoints.Count} checkpoints, final hash {hash:X16}");
        if (mismatch >= 0) { Console.WriteLine($"Desync: first differing checkpoint after step {mismatch}."); return 1; }
        Console.WriteLine("All checkpoints match.");
        return 0;
    }
    catch (NotSupportedException e)
    {
        Console.Error.WriteLine($"Unported game path: {e.Message}");
        return 1;
    }
}
