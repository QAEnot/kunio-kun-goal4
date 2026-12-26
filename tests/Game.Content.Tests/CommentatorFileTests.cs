using Kunio.Game.Content.Packs;
using Kunio.Game.Content.Text;

namespace Kunio.Game.Content.Tests;

public sealed class CommentatorFileTests : IDisposable
{
    private readonly string _mods = Directory.CreateTempSubdirectory().FullName;
    private readonly HashSet<string> _events = ["hud.goal"];
    private readonly PixelFont _font = PixelFont.Create([new Dictionary<string, byte[]> { ["A"] = new byte[8] }]);
    public void Dispose() => Directory.Delete(_mods, true);

    [Fact]
    public void VariantsPreserveLegacyProfilesAndValidateEverySequence()
    {
        string path = Path.Combine(_mods, "commentator.json");
        File.WriteAllText(path, """{"Version":1,"Reactions":{"hud.goal":[{"First":"A","Second":"","Ticks":8}]}}""");
        CommentatorFile Read() => CommentatorFile.Load(_mods, _font, _events);
        var file = Read();
        const string key = "hud.goal";
        var first = Assert.Single(file.Variants(key));
        CommentatorCue[] second = [new("AA", "", 4), new("A", "A", 3)];
        file.SetVariants(key, [first, second]);
        file.Save(_mods, _font, _events);
        var saved = Read();
        Assert.Equal(2, saved.Version);
        Assert.Equal(first, saved.Variants(key)[0]);
        Assert.Equal(second, saved.Variants(key)[1]);
        foreach (var bad in new CommentatorCue[][][] { [first, []], [first, [new("AAAAAAAAA", "", 1)]],
            Enumerable.Repeat(first, CommentatorFile.MaxVariants + 1).ToArray() })
        {
            file.SetVariants(key, bad);
            Assert.Throws<InvalidDataException>(() => file.Save(_mods, _font, _events));
        }
        Assert.Equal(second, Read().Variants(key)[1]);
        saved.SetVariants(key, [second]);
        saved.Save(_mods, _font, _events);
        Assert.Equal(1, Read().Version);
        Assert.Equal(second, Assert.Single(Read().Variants(key)));
        saved.SetVariants(key, []);
        saved.Save(_mods, _font, _events);
        Assert.Empty(Read().Variants(key));
    }

    [Fact]
    public void RoundTripAndRejectedChangesKeepLastGoodFile()
    {
        CommentatorFile Read() => CommentatorFile.Load(_mods, _font, _events);
        var file = Read();
        Assert.Empty(file.Reactions);
        var art = new StadiumAnimation(20, 22, [new StadiumCel(3, new byte[440]),
            new StadiumCel(6, Enumerable.Repeat((byte)64, 440).ToArray())], ClipMode.PingPong);
        var first = new CommentatorCue("AAAAAAAA", "a a", 600, art);
        file.Reactions["hud.goal"] = [first, new("", "", 1)];
        file.Save(_mods, _font, _events);
        var loaded = Read().Reactions["hud.goal"];
        Assert.Equal(2, loaded.Length);
        Assert.Equal(ClipMode.PingPong, loaded[0].Portrait!.Mode);
        Assert.Equal(64, loaded[0].Portrait!.Frames[1].Pixels.Span[12]);
        Assert.Equal(1, loaded[1].Ticks);
        foreach (var bad in new[] { first with { Ticks = 0 }, first with { Ticks = 601 },
            first with { First = "AAAAAAAAA" }, first with { Second = "😃" }, first with { First = "" },
            first with { First = "\n" }, first with { Portrait = art with { Height = 21 } } })
        {
            file.Reactions["hud.goal"] = [bad];
            Assert.Throws<InvalidDataException>(() => file.Save(_mods, _font, _events));
        }
        file.Reactions["hud.goal"] = Enumerable.Repeat(first, 13).ToArray();
        Assert.Throws<InvalidDataException>(() => file.Save(_mods, _font, _events));
        Assert.Equal(600, Read().Reactions["hud.goal"][0].Ticks);
        Assert.Throws<InvalidDataException>(() => CommentatorFile.Load(_mods, _font, new HashSet<string>()));
    }
}
