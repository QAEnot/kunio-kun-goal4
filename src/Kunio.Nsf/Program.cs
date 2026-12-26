using System.Runtime.InteropServices;
using Kunio.Game.Audio;

// One local track per process. stdout carries only fixed-size, mono PCM blocks.
// The helper knows nothing about Godot, the match, network endpoints or player profiles.
try
{
    // A looping decoder must also stop if the game exits without disposing the stream.
    if (args.Length != 1 || !int.TryParse(args[0], out int pid)) return 2;
    using var parent = System.Diagnostics.Process.GetProcessById(pid);
    parent.Exited += (_, _) => Environment.Exit(0);
    parent.EnableRaisingEvents = true;
    if (parent.HasExited) return 1;
    NativeLibrary.SetDllImportResolver(typeof(NsfPlayer).Assembly, (name, _, _) =>
        name == NsfPlayer.Library ? NativeLibrary.Load(Path.Combine(AppContext.BaseDirectory, name + ".dll")) : IntPtr.Zero);
    using var input = new BinaryReader(Console.OpenStandardInput());
    int number = input.ReadInt32(), seconds = input.ReadInt32();
    bool loop = input.ReadBoolean();
    int length = input.ReadInt32();
    if (length is <= 128 or > 1048576) return 2;
    byte[] data = new byte[length];
    input.BaseStream.ReadExactly(data);
    using var player = new NsfPlayer(data, number, loop, seconds);
    using var output = Console.OpenStandardOutput();
    var samples = new float[IsolatedNsf.BlockSamples];
    while (!player.Ended)
    {
        Array.Clear(samples);
        player.Mix(samples, 1);
        output.Write(MemoryMarshal.AsBytes(samples.AsSpan()));
    }
    return 0;
}
catch (Exception) { return 1; } // The parent handles a closed pipe or nonzero exit as a local fallback.
