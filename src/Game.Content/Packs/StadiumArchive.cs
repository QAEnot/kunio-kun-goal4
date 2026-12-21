using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;

namespace Kunio.Game.Content.Packs;

/// <summary>A checked archive can be previewed and installed without reading a second file on confirmation.</summary>
public sealed class StadiumArchive
{
    private sealed record Manifest(int Version, string StadiumSha256, MusicTrack? Track);
    private const int ManifestLimit = 64 * 1024, ArchiveLimit = 36 * 1024 * 1024;
    private readonly StadiumFile _design;
    private readonly NsfSource? _source;
    public MusicTrack? Track { get; }
    public byte[] MusicBytes() => _source?.Data.ToArray() ?? Array.Empty<byte>();
    public StadiumFile Preview() => _design.Copy();
    public string Name => _design.Name;
    public int Layers => _design.Objects.Length;

    private StadiumArchive(StadiumFile design, MusicTrack? track, NsfSource? source)
    {
        _design = design;
        Track = track;
        _source = source;
    }

    private static void CheckMusic(StadiumFile design, MusicTrack? track, NsfSource? source)
    {
        if (track == null && source == null && design.Music == "") return;
        if (track == null || source == null || track.Hash != source.Hash || track.Number < 1 ||
            track.Number > source.Count || track.Id != design.Music || string.IsNullOrWhiteSpace(track.Name) ||
            track.Name.Length > 100 || track.Name.Any(char.IsControl) || track.Album == null || track.Author == null ||
            track.Volume is < 0 or > 100 || track.Seconds is < 1 or > 3600)
            throw new InvalidDataException("Invalid stadium music");
    }

    internal static StadiumObject Portable(StadiumObject item, Func<string, byte[]?> emblem)
    {
        if (item.Kind is not (StadiumObjectKind.Emblem or StadiumObjectKind.Flag) ||
            item.Badge != null || item.Team.Length == 0 || item.Team.StartsWith("classic/", StringComparison.Ordinal))
            return item;
        var pixels = emblem(item.Team) ?? throw new InvalidDataException("Missing team emblem: " + item.Team);
        return item with { Badge = pixels };
    }

    public static void Export(string path, StadiumFile design, MusicLibrary library, Func<string, byte[]?> emblem)
    {
        design.Validate();
        var copy = design with { Objects = design.Objects.Select(o => Portable(o, emblem)).ToArray() };
        copy.Validate();
        byte[] data = JsonSerializer.SerializeToUtf8Bytes(copy);
        if (data.Length > StadiumLibrary.DesignLimit) throw new InvalidDataException("Stadium too large");
        MusicTrack? track = null;
        NsfSource? source = null;
        if (design.Music != "")
        {
            if (!library.Tracks.TryGetValue(design.Music, out track))
                throw new InvalidDataException("Missing stadium music");
            source = NsfSource.Parse(library.Read(track), track.Name);
        }
        CheckMusic(design, track, source);
        byte[] info = JsonSerializer.SerializeToUtf8Bytes(new Manifest(1, Convert.ToHexString(SHA256.HashData(data)), track));
        if (info.Length > ManifestLimit) throw new InvalidDataException("Archive manifest too large");

        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, true))
        {
            void Add(string name, byte[] bytes)
            {
                using var output = zip.CreateEntry(name).Open();
                output.Write(bytes);
            }
            Add("manifest.json", info);
            Add("stadium.json", data);
            if (source != null) Add("stadium.nsf", source.Data);
        }
        MusicLibrary.Write(path, buffer.ToArray());
    }

    // Never use an entry name as a filesystem path. Bound both declared and actual expanded sizes.
    private static byte[] Member(ZipArchive zip, string name, int maximum)
    {
        var entry = zip.GetEntry(name) ?? throw new InvalidDataException("Missing " + name);
        if (entry.Length < 1 || entry.Length > maximum) throw new InvalidDataException("Invalid size for " + name);
        using var stream = entry.Open();
        var bytes = new byte[entry.Length];
        stream.ReadExactly(bytes);
        if (stream.ReadByte() != -1) throw new InvalidDataException("Excess data in " + name);
        return bytes;
    }

    public static StadiumArchive Read(string path)
    {
        using var input = File.OpenRead(path);
        if (input.Length > ArchiveLimit) throw new InvalidDataException("Stadium ZIP exceeds 36 MiB");
        using var zip = new ZipArchive(input, ZipArchiveMode.Read);
        if (zip.Entries.Count is not (2 or 3)) throw new InvalidDataException("Invalid stadium ZIP");
        var info = JsonSerializer.Deserialize<Manifest>(Member(zip, "manifest.json", ManifestLimit));
        if (info?.Version != 1 || zip.Entries.Count != (info.Track == null ? 2 : 3))
            throw new InvalidDataException("Unsupported stadium ZIP");
        var data = Member(zip, "stadium.json", StadiumLibrary.DesignLimit);
        if (Convert.ToHexString(SHA256.HashData(data)) != info.StadiumSha256)
            throw new InvalidDataException("Damaged stadium data");
        // Artwork is base64. Even 64 full crowds have fewer than 4,000 frames.
        // Bound metadata before a compact array of invalid objects can expand into a huge graph.
        var reader = new Utf8JsonReader(data);
        int tokens = 0;
        while (reader.Read())
            if (++tokens > 250000) throw new InvalidDataException("Too much stadium metadata");
        var design = JsonSerializer.Deserialize<StadiumFile>(data) ?? throw new InvalidDataException("Missing stadium");
        design.Validate();
        foreach (var item in design.Objects) Portable(item, _ => null);
        var source = info.Track == null ? null : NsfSource.Parse(Member(zip, "stadium.nsf", 1048576), info.Track.Name);
        CheckMusic(design, info.Track, source);
        return new StadiumArchive(design, info.Track, source);
    }

    internal StadiumFile Copy(string name) => _design.Copy() with { Name = name, Id = Guid.NewGuid() };

    internal void InstallMusic(string mods)
    {
        if (Track != null) new MusicLibrary(mods).InstallShared(_source!, Track);
    }
}

public sealed partial class StadiumLibrary
{
    public string ImportName(StadiumArchive archive)
    {
        string name = archive.Name;
        for (int i = 2; _designs.Values.Any(s => StringComparer.OrdinalIgnoreCase.Equals(s.Name, name)); i++)
        {
            string suffix = $" ({i})";
            int length = Math.Min(40 - suffix.Length, archive.Name.Length);
            if (char.IsHighSurrogate(archive.Name[length - 1])) length--;
            name = archive.Name[..length].TrimEnd() + suffix;
        }
        return name;
    }

    public StadiumFile Import(StadiumArchive archive)
    {
        var design = archive.Copy(ImportName(archive));
        Save(design);
        try { archive.InstallMusic(_mods); }
        catch
        {
            Remove(design.Id);
            throw;
        }
        return design;
    }
}
