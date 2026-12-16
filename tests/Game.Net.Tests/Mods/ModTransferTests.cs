using System.Security.Cryptography;
using Kunio.Game.Net.Messages;
using Kunio.Game.Net.Mods;
using Kunio.Game.Net.Tests.Server;

namespace Kunio.Game.Net.Tests.Mods;

/// <summary>E7.w: the mod transfer (NETPLAY.md §5 "Mods"): ModList, ModRequest, ModChunk; the server's offer, the client's cache.</summary>
public sealed class ModTransferTests : IDisposable
{
    private readonly string _cache = Path.Combine(Path.GetTempPath(), "kunio-netmods-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_cache)) Directory.Delete(_cache, true);
    }

    private static byte[] Bytes(int n, int seed) => Enumerable.Range(0, n).Select(i => (byte)(i * 31 + seed)).ToArray();

    private static ModOfferSet Offer() => new(new[]
    {
        ("demo", "1.0.2", (IReadOnlyList<(string, byte[])>)new List<(string, byte[])>
        {
            ("manifest.json", Bytes(300, 1)), ("teams/wolves.team.json", Bytes(900, 2)), ("graphics/wolves.art.bin", Bytes(10000, 3)),
        }),
        ("my-teams", "1.0.0", new List<(string, byte[])> { ("manifest.json", Bytes(200, 4)), ("teams/empty.team.json", Array.Empty<byte>()) }),
    });

    // Requests answered at once by the offer until the download stops; returns the number of requests.
    private static int Run(ModDownload d, ModOfferSet offer, Func<ModChunk, ModChunk>? tamper = null)
    {
        var queue = new Queue<ModRequest>();
        int requests = 0;
        var download = new ModDownload(offer.List, d.Folders[0][..d.Folders[0].LastIndexOf(Path.DirectorySeparatorChar)], r => { queue.Enqueue(r); requests++; });
        download.Start();
        while (queue.Count > 0)
        {
            ModChunk chunk = offer.Chunk(queue.Dequeue())!;
            download.OnChunk(tamper?.Invoke(chunk) ?? chunk);
        }
        Assert.Equal(download.Done, download.Error == null);
        return requests;
    }

    [Fact]
    public void MessagesSurviveTheRoundTrip()
    {
        ModList list = Offer().List;
        var read = (ModList)MessageCodec.Read(MessageCodec.ToBytes(list));
        Assert.Equal(new[] { "demo", "my-teams" }, read.Mods.Select(m => m.Id));
        Assert.Equal("1.0.2", read.Mods[0].Version);
        Assert.Equal(new[] { 300, 900, 10000 }, read.Mods[0].Files.Select(f => f.Size));
        Assert.Equal(SHA256.HashData(Bytes(900, 2)), read.Mods[0].Files[1].Sha256.ToArray());
        Assert.Equal("graphics/wolves.art.bin", read.Mods[0].Files[2].Path);

        var request = (ModRequest)MessageCodec.Read(MessageCodec.ToBytes(new ModRequest(1, 2, 8192)));
        Assert.Equal((1, 2, 8192), (request.Mod, request.File, request.Offset));
        var chunk = (ModChunk)MessageCodec.Read(MessageCodec.ToBytes(new ModChunk(0, 2, 4096, Bytes(4096, 9))));
        Assert.Equal((0, 2, 4096), (chunk.Mod, chunk.File, chunk.Offset));
        Assert.Equal(Bytes(4096, 9), chunk.Data.ToArray());

        // Paths stay inside the mod's folder; a mod has a manifest; chunks are at most 4096 bytes.
        foreach (string bad in new[] { "../x", "a/../b", "/abs", "C:x", "Teams/x", "a//b", "" })
            Assert.False(ModFile.ValidPath(bad), bad);
        Assert.Throws<ArgumentException>(() => new ModOffer("demo", "1", new[] { new ModFile("teams/a.json", 1, new byte[32]) }));
        Assert.ThrowsAny<ArgumentException>(() => new ModChunk(0, 0, 0, new byte[4097]));
        byte[] wire = MessageCodec.ToBytes(list);
        int at = Array.IndexOf(wire, (byte)'t');                                       // "teams/…" → "..ams/…"
        wire[at] = (byte)'.'; wire[at + 1] = (byte)'.';
        Assert.ThrowsAny<FormatException>(() => MessageCodec.Read(wire));
    }

    [Fact]
    public void AServersModVersionCannotLeadOutOfTheCache()
    {
        // E25.w: the cache folder is <cache>/<id>-<version>-<hash>; a version is one plain name segment.
        var files = new[] { new ModFile("manifest.json", 1, new byte[32]) };
        foreach (string bad in new[] { "x/../../../Desktop/a", "1\\..\\..\\x", "..", ".", "C:x", "/abs", "1 0", "", "версия" })
            Assert.Throws<ArgumentException>(() => new ModOffer("demo", bad, files));
        foreach (string good in new[] { "1.0.0", "1.0.2", "2.10.0-beta.1", "1.0.0+build_7", "1..2" })
            Assert.Equal(good, new ModOffer("demo", good, files).Version);

        byte[] wire = MessageCodec.ToBytes(Offer().List);                              // "1.0.2" → "../.." on the wire
        int at = Array.IndexOf(wire, (byte)'1');
        Assert.Equal("1.0.2", System.Text.Encoding.ASCII.GetString(wire, at, 5));
        System.Text.Encoding.ASCII.GetBytes("../..").CopyTo(wire, at);
        Assert.ThrowsAny<FormatException>(() => MessageCodec.Read(wire));

        var download = new ModDownload(Offer().List, _cache, _ => { });
        Assert.All(download.Folders, f => Assert.StartsWith(Path.GetFullPath(_cache) + Path.DirectorySeparatorChar, Path.GetFullPath(f)));
    }

    [Fact]
    public void DownloadFillsTheCacheAndReusesIt()
    {
        ModOfferSet offer = Offer();
        var first = new ModDownload(offer.List, _cache, _ => { });
        Assert.Equal(11400, first.Total);
        Assert.Equal(2, first.Folders.Count);
        Assert.StartsWith(Path.Combine(_cache, "demo-1.0.2-"), first.Folders[0]);
        Assert.Equal(1 + 1 + 3 + 1, Run(first, offer));                                // manifest, team, art in 3 chunks, manifest; the empty file is not asked for
        Assert.Equal(Bytes(10000, 3), File.ReadAllBytes(Path.Combine(first.Folders[0], "graphics", "wolves.art.bin")));
        Assert.Empty(File.ReadAllBytes(Path.Combine(first.Folders[1], "teams", "empty.team.json")));
        Assert.Equal(0, Run(first, offer));                                            // all in the cache: nothing asked

        File.WriteAllBytes(Path.Combine(first.Folders[0], "teams", "wolves.team.json"), Bytes(900, 7));   // a changed file is fetched again
        Assert.Equal(1, Run(first, offer));
        Assert.Equal(Bytes(900, 2), File.ReadAllBytes(Path.Combine(first.Folders[0], "teams", "wolves.team.json")));
    }

    [Fact]
    public void ABadChunkStopsTheDownload()
    {
        ModOfferSet offer = Offer();
        var d = new ModDownload(offer.List, _cache, _ => { });
        var queue = new Queue<ModRequest>();
        var download = new ModDownload(offer.List, _cache, queue.Enqueue);
        download.Start();
        ModChunk c = offer.Chunk(queue.Dequeue())!;
        byte[] data = c.Data.ToArray();
        data[0] ^= 1;
        download.OnChunk(new ModChunk(c.Mod, c.File, c.Offset, data));
        Assert.False(download.Done);
        Assert.Contains("SHA-256", download.Error);
        Assert.False(File.Exists(Path.Combine(d.Folders[0], "manifest.json")));
        Assert.Null(offer.Chunk(new ModRequest(2, 0, 0)));                              // outside the offer
        Assert.Null(offer.Chunk(new ModRequest(0, 1, 900)));
    }

    [Fact]
    public void TheServerOffersItsModsAfterWelcomeAndAnswersRequests()
    {
        var room = new ServerCoreTests.Room(setup: o => o.Mods = Offer());
        ServerCoreTests.Client a = room.Join("a");
        ModList list = Assert.Single(a.Got<ModList>());
        var download = new ModDownload(list, _cache, a.Send);
        download.Start();
        for (int i = 0; i < 200 && !download.Done && download.Error == null; i++)
        {
            room.Pump(2);
            foreach (ModChunk chunk in a.Got<ModChunk>().ToList()) { a.Received.Remove(chunk); download.OnChunk(chunk); }
        }
        Assert.True(download.Done, download.Error);
        Assert.Equal(11400, download.Received);
        Assert.Empty(new ServerCoreTests.Room().Join("b").Got<ModList>());              // a server without mods sends no list
    }
}
