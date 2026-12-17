using System.Collections.Generic;
using System.Linq;
using Kunio.Game.Net.Client;
using Xunit;

namespace Kunio.Game.Net.Tests.Client;

/// <summary>E31.e: the debug mode's bot settings (ranges, apply to all, storage, names).</summary>
public sealed class DebugRoomSettingsTests
{
    [Fact]
    public void ValuesStepWithinTheirRanges()
    {
        var s = new DebugRoomSettings();
        Assert.Equal(DebugRoomSettings.DefaultCount, s.Count);
        s.Count = 0;
        Assert.Equal(1, s.Count);
        s.Count = 40;
        Assert.Equal(11, s.Count);
        s.Change(2, 0, +3);
        Assert.Equal(DebugRoomSettings.DefaultPing + 30, s.Bots[2].Ping);
        s.Change(2, 1, -100);
        Assert.Equal(0, s.Bots[2].Jitter);
        for (int i = 0; i < 80; i++) s.Change(2, 2, +1);
        Assert.Equal(DebugRoomSettings.MaxLoss, s.Bots[2].Loss);
        for (int i = 0; i < 200; i++) s.Change(2, 0, +1);
        Assert.Equal(DebugRoomSettings.MaxPing, s.Bots[2].Ping);
        Assert.Equal(DebugRoomSettings.DefaultPing, s.Bots[3].Ping);           // the others untouched
    }

    [Fact]
    public void ApplyToAllCopiesTheFirstBot()
    {
        var s = new DebugRoomSettings();
        s.Change(0, 0, 4);
        s.Change(0, 2, 7);
        s.ApplyToAll();
        Assert.All(s.Bots, b => { Assert.Equal(DebugRoomSettings.DefaultPing + 40, b.Ping); Assert.Equal(7, b.Loss); });
        s.Change(1, 2, 1);
        Assert.Equal(7, s.Bots[0].Loss);                                       // copies, not shared
    }

    [Fact]
    public void RoundTripsAndClampsTheStoredSections()
    {
        var s = new DebugRoomSettings { Count = 7 };
        s.Change(6, 0, 5);
        s.Change(6, 1, 2);
        s.Change(6, 2, 3);
        var back = DebugRoomSettings.FromSections(s.ToSections().ToDictionary(p => p.Key, p => (IReadOnlyDictionary<string, string>)p.Value));
        Assert.Equal(7, back.Count);
        Assert.Equal(s.Bots[6].Ping, back.Bots[6].Ping);
        Assert.Equal(s.Bots[6].Jitter, back.Bots[6].Jitter);
        Assert.Equal(3, back.Bots[6].Loss);

        var bad = DebugRoomSettings.FromSections(new Dictionary<string, IReadOnlyDictionary<string, string>>
        {
            ["debug"] = new Dictionary<string, string> { ["count"] = "x" },
            ["bot.0"] = new Dictionary<string, string> { ["ping"] = "99999", ["loss"] = "-4" },
        });
        Assert.Equal(DebugRoomSettings.DefaultCount, bad.Count);
        Assert.Equal(DebugRoomSettings.MaxPing, bad.Bots[0].Ping);
        Assert.Equal(0, bad.Bots[0].Loss);
        Assert.Equal(DebugRoomSettings.DefaultJitter, bad.Bots[0].Jitter);
    }

    [Fact]
    public void NamesAreShortDifferentAndEndInB()
    {
        string[] names = DebugRoomSettings.Names(11, seed: 5);
        Assert.Equal(11, names.Distinct().Count());
        Assert.All(names, n =>
        {
            Assert.EndsWith("_b", n);
            Assert.InRange(n.Length - 2, 4, 5);
            Assert.True(n.Substring(0, n.Length - 2).All(c => c >= 'a' && c <= 'z'));
        });
        Assert.Equal(names, DebugRoomSettings.Names(11, seed: 5));
        Assert.NotEqual(names, DebugRoomSettings.Names(11, seed: 6));
    }
}
