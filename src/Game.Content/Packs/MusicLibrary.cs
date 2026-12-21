using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Kunio.Game.Content.Packs;

// A file can contain many songs. Changing names or mix preferences never changes network identity.
public sealed record MusicTrack(string Hash, int Number, string Name, string Album, string Author,
    int Volume = 80, bool Loop = true, int Seconds = 180, bool Visible = true, bool Random = true)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public string Id => $"{Hash[..24]}-{Number:D3}";
}

public sealed record NsfSource(byte[] Data, string Hash, string Title, string Author, int Count)
{
    public static NsfSource Read(string path)
    {
        using var stream = File.OpenRead(path);
        if (stream.Length is <= 128 or > 1048576) throw new InvalidDataException("NSF: 129 B - 1 MiB");
        var data = new byte[stream.Length];
        stream.ReadExactly(data);
        return Parse(data, Path.GetFileNameWithoutExtension(path));
    }

    internal static NsfSource Parse(byte[] data, string fallback)
    {
        if (data.Length is <= 128 or > 1048576 || !data.AsSpan(0, 6).SequenceEqual("NESM\u001a\u0001"u8) || data[6] == 0)
            throw new InvalidDataException("Expected NSF v1 with at least one track");
        string Field(int offset) => Encoding.Latin1.GetString(data, offset, 32).Split('\0')[0].Trim();
        string title = Field(14);
        return new(data, Convert.ToHexString(SHA256.HashData(data)), title.Length > 0 ? title : fallback, Field(46), data[6]);
    }
}

/// <summary>Local audio only. Kept outside gameplay manifests, server transfers and team identifiers.</summary>
public sealed class MusicLibrary
{
    private readonly string _folder;
    private readonly Dictionary<string, string> _paths = new();
    public Dictionary<string, MusicTrack> Tracks { get; } = new();
    public List<string> Errors { get; } = new();
    private bool _canSave = true;
    private readonly List<MusicTrack> _owned = new();
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public MusicLibrary(string mods)
    {
        _folder = Path.Combine(mods, "MyMusic", "music");
        if (!Directory.Exists(mods)) return;
        string[] directories;
        try { directories = Directory.GetDirectories(mods); }
        catch (Exception e) when (IsFileError(e)) { Errors.Add(e.Message); _canSave = false; return; }
        foreach (string dir in directories.OrderBy(d => d, StringComparer.Ordinal))
        {
            string folder = Path.Combine(dir, "music");
            string file = Path.Combine(folder, "tracks.json");
            if (!File.Exists(file)) continue;
            bool own = string.Equals(folder, _folder, StringComparison.OrdinalIgnoreCase);
            try
            {
                if (new FileInfo(file).Length > 4 * 1024 * 1024) throw new InvalidDataException(file);
                var rows = JsonSerializer.Deserialize<List<MusicTrack>>(File.ReadAllBytes(file)) ?? throw new InvalidDataException(file);
                var sources = new Dictionary<string, int>();
                var ids = new HashSet<string>();
                foreach (var t in rows)
                {
                    if (t is null || t.Hash is not { Length: 64 } || !t.Hash.All(char.IsAsciiHexDigit) ||
                        t.Number is < 1 or > 255 || t.Name is not { Length: > 0 and <= 100 } ||
                        t.Album == null || t.Author == null || !ids.Add(t.Id) || t.Volume is < 0 or > 100 || t.Seconds is < 1 or > 3600)
                        throw new InvalidDataException(file);
                    if (own) _owned.Add(t);
                    try
                    {
                        string path = Path.Combine(folder, t.Hash + ".nsf");
                        if (!sources.TryGetValue(t.Hash, out int count))
                        {
                            var src = NsfSource.Read(path);
                            sources[t.Hash] = count = src.Hash == t.Hash ? src.Count : 0;
                        }
                        if (count < t.Number) throw new InvalidDataException(path);
                        if (own || !Tracks.ContainsKey(t.Id)) { Tracks[t.Id] = t; _paths[t.Id] = path; }
                    }
                    catch (Exception e) when (IsFileError(e)) { Errors.Add(e.Message); }
                }
            }
            catch (Exception e) when (IsFileError(e))
            {
                Errors.Add(e.Message);
                if (own) _canSave = false;
            }
        }
    }

    public static bool IsFileError(Exception e) => e is IOException or InvalidDataException or UnauthorizedAccessException or JsonException;
    public bool Owned(string id) => _owned.Exists(t => t.Id == id);
    public byte[] Read(MusicTrack t)
    {
        NsfSource src = NsfSource.Read(_paths[t.Id]);
        return src.Hash == t.Hash ? src.Data : throw new InvalidDataException(t.Name);
    }

    public void Save(NsfSource? source, IReadOnlyList<MusicTrack> edits, string? remove = null) =>
        SaveRows(source, edits, remove, false);

    // Keep an existing mix (including read-only mod tracks). Never overwrite a damaged source.
    internal void InstallShared(NsfSource source, MusicTrack track)
    {
        if (Tracks.TryGetValue(track.Id, out var existing))
        {
            if (existing.Hash != source.Hash || !Read(existing).AsSpan().SequenceEqual(source.Data))
                throw new InvalidDataException("Music source conflict");
            return;
        }
        if (Owned(track.Id)) throw new InvalidDataException("Repair local music track first");
        SaveRows(source, new[] { track }, null, true);
    }

    private void SaveRows(NsfSource? source, IReadOnlyList<MusicTrack> edits, string? remove, bool importing)
    {
        if (!_canSave) throw new InvalidDataException("Repair MyMusic/music/tracks.json first.");
        var rows = _owned.Where(t => t.Id != remove).ToList();
        foreach (var t in edits)
        {
            if (string.IsNullOrWhiteSpace(t.Name) || t.Name.Length > 100 || t.Volume is < 0 or > 100 ||
                t.Seconds is < 1 or > 3600 || (source != null && (source.Hash != t.Hash || t.Number < 1 || t.Number > source.Count)))
                throw new InvalidDataException("Invalid track");
            int i = rows.FindIndex(old => old.Id == t.Id);
            if (i >= 0) rows[i] = t;
            else if (source != null) rows.Add(t);
            else throw new InvalidDataException("Read-only track");
        }
        byte[] json = JsonSerializer.SerializeToUtf8Bytes(rows, Json);
        if (json.Length > 4 * 1024 * 1024) throw new InvalidDataException("Library too large");
        Directory.CreateDirectory(_folder);
        string? added = null;
        if (source != null)
        {
            if (Convert.ToHexString(SHA256.HashData(source.Data)) != source.Hash) throw new InvalidDataException("NSF changed");
            string path = Path.Combine(_folder, source.Hash + ".nsf");
            if (importing && File.Exists(path))
            {
                if (NsfSource.Read(path).Hash != source.Hash) throw new InvalidDataException("Music source conflict");
            }
            else
            {
                Write(path, source.Data, !importing);
                if (importing) added = path;
            }
        }
        try { Write(Path.Combine(_folder, "tracks.json"), json); }
        catch
        {
            if (added != null) File.Delete(added);
            throw;
        }
        _owned.Clear();
        _owned.AddRange(rows);
    }

    public static void Write(string path, byte[] bytes, bool overwrite = true)
    {
        string tmp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try { File.WriteAllBytes(tmp, bytes); File.Move(tmp, path, overwrite); }
        finally { File.Delete(tmp); }
    }
}
