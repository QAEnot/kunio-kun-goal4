using System.Collections.Generic;
using System.Linq;
using Kunio.Game.Net.Client;
using Xunit;

namespace Kunio.Game.Net.Tests.Client;

/// <summary>E31.a: the network screen's saved configs (cycle, save, delete, storage, the old single config).</summary>
public sealed class NetConfigsTests
{
    private static NetConfig Config(string name) => new() { Name = name, Address = name + ".host", Port = "7777", Key = "k", PlayerName = "p" };

    private static IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Read(Dictionary<string, Dictionary<string, string>> s) =>
        s.ToDictionary(p => p.Key, p => (IReadOnlyDictionary<string, string>)p.Value);

    private static NetConfigs Two()
    {
        var c = NetConfigs.FromSections(new Dictionary<string, IReadOnlyDictionary<string, string>>());
        c.Save(Config("one"));
        c.Next();
        c.Save(Config("two"));
        return c;
    }

    [Fact]
    public void EmptyListShowsTheNewConfig()
    {
        var c = NetConfigs.FromSections(new Dictionary<string, IReadOnlyDictionary<string, string>>());
        Assert.True(c.IsNew);
        Assert.Equal("", c.Values.Address);
        c.Next();
        Assert.True(c.IsNew);
        c.Previous();
        Assert.True(c.IsNew);
    }

    [Fact]
    public void CyclesThroughTheNewOneBothWays()
    {
        var c = Two();
        Assert.Equal(1, c.Current);
        c.Next();
        Assert.True(c.IsNew);
        c.Next();
        Assert.Equal(0, c.Current);
        Assert.Equal("one", c.Values.Name);
        c.Previous();
        Assert.True(c.IsNew);
        c.Previous();
        Assert.Equal("two", c.Values.Name);
    }

    [Fact]
    public void SaveReplacesTheCurrentOrAppendsTheNewOne()
    {
        var c = Two();
        NetConfig v = c.Values;
        v.Address = "changed";
        Assert.Equal(1, c.Save(v));
        Assert.Equal(2, c.Count);
        Assert.Equal("changed", c[1].Address);
        v.Address = "again";
        Assert.Equal("changed", c[1].Address);                                  // stored as a copy
        c.Next();
        Assert.Equal(2, c.Save(Config("three")));
        Assert.Equal(3, c.Count);
        Assert.False(c.IsNew);
    }

    [Fact]
    public void DeleteRemovesTheCurrentOneAndKeepsThePosition()
    {
        var c = Two();
        c.Next();
        Assert.False(c.Delete());                                               // the new one cannot be deleted
        c.Next();                                                               // "one"
        Assert.True(c.Delete());
        Assert.Equal(1, c.Count);
        Assert.Equal("two", c.Values.Name);
        Assert.True(c.Delete());
        Assert.True(c.IsNew);
        Assert.Equal(0, c.Count);
    }

    [Fact]
    public void RoundTripsTheStoredSections()
    {
        var c = Two();
        NetConfig w = c.Values;
        w.Watch = true;
        w.Mednafen = true;
        c.Save(w);
        c.Previous();
        var sections = c.ToSections(k => k == "k" ? "opaque" : null);
        Assert.DoesNotContain("key", sections["config.0"].Keys);
        var back = NetConfigs.FromSections(Read(sections), s => s == "opaque" ? "k" : null);
        Assert.Equal(2, back.Count);
        Assert.Equal(0, back.Current);
        Assert.True(back[0].SameAs(c[0]));
        Assert.True(back[1].SameAs(c[1]));
        Assert.True(back[1].Watch);
        Assert.True(back[1].Mednafen);
        Assert.False(back[0].Mednafen);
        Assert.DoesNotContain("password", c.ToSections()["config.1"].Keys);
    }

    [Fact]
    public void MigratesMultipleKeysAndPreservesLockedValuesUntilReplacedOrDeleted()
    {
        var c = NetConfigs.FromSections(Read(new()
        {
            ["config.0"] = new() { ["key"] = "legacy-room", ["password"] = "transient" },
            ["config.1"] = new() { ["key"] = "another" },
        }));
        Assert.True(c.NeedsMigration);
        Assert.Equal("legacy-room", c.Values.Key);
        var blocked = c.ToSections(_ => null);
        Assert.DoesNotContain(blocked.Values, v => v.ContainsKey("key") || v.ContainsKey("password") || v.ContainsKey("protectedKey"));
        var encoded = c.ToSections(key => key == "legacy-room" ? "sealed1" : "sealed2");
        var locked = NetConfigs.FromSections(Read(encoded), _ => null);
        Assert.True(locked.HasLockedKey);
        Assert.Empty(locked.Values.Key);
        Assert.Equal("sealed1", locked.ToSections()["config.0"]["protectedKey"]);
        Assert.True(locked.Delete());
        Assert.Equal("sealed2", locked.ToSections()["config.0"]["protectedKey"]);
        var open = NetConfigs.FromSections(Read(locked.ToSections()), _ => "another");
        Assert.False(open.NeedsMigration);
        Assert.Equal("another", open.Values.Key);
        var forgotten = open.Values;
        forgotten.Key = "";
        open.Save(forgotten);
        Assert.DoesNotContain("protectedKey", open.ToSections(_ => "should not be called")["config.0"].Keys);
    }

    [Fact]
    public void MigratesTheOldSingleConfig()
    {
        var old = new Dictionary<string, IReadOnlyDictionary<string, string>>
        {
            ["net"] = new Dictionary<string, string> { ["address"] = "10.0.0.5", ["port"] = "7000", ["key"] = "room", ["name"] = "Kunio", ["watch"] = "True" },
        };
        var c = NetConfigs.FromSections(old);
        Assert.Equal(1, c.Count);
        Assert.Equal(0, c.Current);
        NetConfig v = c.Values;
        Assert.Equal("10.0.0.5", v.Name);
        Assert.Equal("10.0.0.5", v.Address);
        Assert.Equal("7000", v.Port);
        Assert.Equal("room", v.Key);
        Assert.True(c.NeedsMigration);
        Assert.DoesNotContain("key", c.ToSections()["config.0"].Keys);
        Assert.Equal("Kunio", v.PlayerName);
        Assert.True(v.Watch);
        Assert.False(v.Mednafen);
        Assert.False(NetConfigs.FromSections(Read(c.ToSections())).IsNew);
    }

    [Fact]
    public void StoredConfigsWinOverTheOldSectionAndTheIndexIsClamped()
    {
        var s = new Dictionary<string, IReadOnlyDictionary<string, string>>
        {
            ["net"] = new Dictionary<string, string> { ["address"] = "old" },
            ["config.0"] = new Dictionary<string, string> { ["name"] = "new", ["address"] = "a" },
            ["state"] = new Dictionary<string, string> { ["current"] = "9" },
        };
        var c = NetConfigs.FromSections(s);
        Assert.Equal(1, c.Count);
        Assert.True(c.IsNew);
        Assert.Equal("new", c[0].Name);
        Assert.Equal("", c[0].Key);
    }
}
