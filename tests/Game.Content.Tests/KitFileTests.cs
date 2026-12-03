using System.Text;
using Kunio.Game.Content.Kits;
using Kunio.Game.Content.Packs;

namespace Kunio.Game.Content.Tests;

/// <summary>E16.a: kit files (docs/CONTENT_PACKS.md §3.14).</summary>
public sealed class KitFileTests
{
    private static IReadOnlyList<KitEntry> Parse(string json) => KitFile.Parse(Encoding.UTF8.GetBytes(json), "test", "kits/test.json");

    private static void Fails(string json, PackError code)
    {
        var e = Assert.Throws<PackValidationException>(() => Parse(json));
        Assert.True(e.Code == code, $"expected {code}, got {e.Code}: {e.Message}");
    }

    [Fact]
    public void ParsesTeamsKeepersAndColours()
    {
        IReadOnlyList<KitEntry> kits = Parse(
            "{\"kits\":[{\"team\":0,\"colours\":{\"shirt\":\"#E02020\",\"shirtShade\":\"#a01010\",\"shorts\":\"nes:30\",\"socks\":\"nes:0f\"}}," +
            "{\"team\":13,\"keeper\":true,\"colours\":{\"outline\":\"nes:0F\",\"skin\":\"#FFCC99\",\"hair\":\"#000000\",\"shortsShade\":\"nes:00\"}}]}");
        Assert.Equal(2, kits.Count);
        Assert.Equal((0, false), (kits[0].Team, kits[0].Keeper));
        Assert.Equal(KitValue.Rgb(0xE0, 0x20, 0x20), kits[0].Colours["shirt"]);
        Assert.Equal(KitValue.Rgb(0xA0, 0x10, 0x10), kits[0].Colours["shirtShade"]);
        Assert.Equal(KitValue.Nes(0x30), kits[0].Colours["shorts"]);
        Assert.Equal(KitValue.Nes(0x0F), kits[0].Colours["socks"]);
        Assert.Equal((13, true), (kits[1].Team, kits[1].Keeper));
        Assert.Equal(4, kits[1].Colours.Count);
        Assert.Equal("#FFCC99", kits[1].Colours["skin"].ToString());
        Assert.Empty(Parse("{\"kits\":[]}"));
    }

    [Theory]
    [InlineData("{\"kits\":[{\"team\":-1,\"colours\":{}}]}", PackError.InvalidValue)]
    [InlineData("{\"kits\":[{\"team\":14,\"colours\":{}}]}", PackError.InvalidValue)]
    [InlineData("{\"kits\":[{\"team\":\"1\",\"colours\":{}}]}", PackError.InvalidValue)]
    [InlineData("{\"kits\":[{\"team\":1,\"keeper\":1,\"colours\":{}}]}", PackError.InvalidValue)]
    [InlineData("{\"kits\":[{\"team\":1,\"colours\":{}},{\"team\":1,\"colours\":{}}]}", PackError.InvalidValue)]
    [InlineData("{\"kits\":[{\"team\":1,\"colours\":{\"cape\":\"#000000\"}}]}", PackError.UnknownField)]
    [InlineData("{\"kits\":[{\"team\":1,\"colours\":{\"shirt\":\"#00000\"}}]}", PackError.InvalidValue)]
    [InlineData("{\"kits\":[{\"team\":1,\"colours\":{\"shirt\":\"#-00000\"}}]}", PackError.InvalidValue)]
    [InlineData("{\"kits\":[{\"team\":1,\"colours\":{\"shirt\":\"nes:40\"}}]}", PackError.InvalidValue)]
    [InlineData("{\"kits\":[{\"team\":1,\"colours\":{\"shirt\":\"NES:16\"}}]}", PackError.InvalidValue)]
    [InlineData("{\"kits\":[{\"team\":1,\"colours\":{\"shirt\":16}}]}", PackError.InvalidValue)]
    [InlineData("{\"kits\":[{\"team\":1,\"colour\":{}}]}", PackError.UnknownField)]
    [InlineData("{\"kits\":[{\"team\":1}]}", PackError.ManifestInvalid)]
    [InlineData("{\"teams\":[]}", PackError.UnknownField)]
    [InlineData("{}", PackError.ManifestInvalid)]
    [InlineData("[]", PackError.ManifestInvalid)]
    [InlineData("{\"kits\":[", PackError.ManifestInvalid)]
    public void RejectsInvalidFiles(string json, PackError code) => Fails(json, code);

    [Fact]
    public void RejectsTooManyKits()
    {
        string many = "{\"kits\":[" + string.Join(",", Enumerable.Range(0, KitFile.MaxEntries + 1).Select(i => $"{{\"team\":{i % 14},\"colours\":{{}}}}")) + "]}";
        Fails(many, PackError.LimitExceeded);
    }
}
