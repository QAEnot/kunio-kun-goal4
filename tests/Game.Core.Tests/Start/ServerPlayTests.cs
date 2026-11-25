using Kunio.Game.Content;
using Kunio.Game.Server;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

/// <summary>E3.5: the server's play command end to end (NewMatch, headless play, replay, verification).</summary>
public class ServerPlayTests(ITestOutputHelper output)
{
    [SkippableTheory]
    [InlineData(0, 1, 0x81, 1, 0x2525)]
    [InlineData(0, 11, 0x41, 2, 0x6D25)]
    [InlineData(0, 7, 0x21, 0, 0x2527)]
    public void PlayRecordsAVerifiableReplay(int team0, int team1, int mode, int humans, int seed)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = ClassicRomImage.Load(LocalAssets.RomPath);
        string path = Path.Combine(Path.GetTempPath(), $"kunio-play-{Guid.NewGuid():N}.knrp");
        var stdout = new StringWriter();
        var stderr = new StringWriter();
        try
        {
            int code = ServerPlay.Execute(new[] { LocalAssets.RomPath, "--team0", team0.ToString(), "--team1", team1.ToString(), "--mode", $"0x{mode:X2}",
                "--humans", humans.ToString(), "--seed", $"0x{seed:X4}", "--steps", "60000", "--out", path }, stdout, stderr);
            output.WriteLine(stdout.ToString() + stderr);
            Assert.Equal(0, code);
            var replay = ClassicReplay.Deserialize(File.ReadAllBytes(path));
            Assert.Equal(-1, replay.Verify(rom.Prg, out ulong hash));
            Assert.Contains($"final hash {hash:X16}", stdout.ToString());
            Assert.Contains("match finished", stdout.ToString());
            Assert.Matches(@"score \d+-\d+", stdout.ToString());
        }
        finally { File.Delete(path); }
    }

    [SkippableFact]
    public void InvalidArgumentsAndUnsupportedOptions()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var o = new StringWriter();
        Assert.Equal(2, ServerPlay.Execute(new[] { LocalAssets.RomPath, "--team0", "0" }, o, o));
        Assert.Equal(2, ServerPlay.Execute(new[] { LocalAssets.RomPath, "--team0", "x", "--team1", "1", "--mode", "0x81", "--humans", "1", "--seed", "0x2525", "--out", "a" }, o, o));
        Assert.Equal(2, ServerPlay.Execute(new[] { LocalAssets.RomPath, "--team0", "0", "--team1", "1", "--mode", "0x18", "--humans", "1", "--seed", "0x2525", "--out", "a" }, o, o));
        Assert.Equal(1, ServerPlay.Execute(new[] { LocalAssets.RomPath, "--team0", "0", "--team1", "1", "--mode", "0x81", "--humans", "1", "--seed", "0x0000", "--out", "a" }, o, o));
        output.WriteLine(o.ToString());
    }
}
