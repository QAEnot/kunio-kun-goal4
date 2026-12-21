using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using Kunio.Game.Core.Flow;

namespace Kunio.Game.Content.Packs;

public sealed record StadiumAmbience(bool Enabled = true, int Crowd = 60, int Chant = 45, int Drum = 55);

public sealed record StadiumWeather(FieldSurface Surface, int Rain, int Wind, int Lightning, int Tornado);

/// <summary>One editable local design. Only the user's paint and preferences are stored.</summary>
public sealed record StadiumFile
{
    public const int PitchWidth = 1024, PitchHeight = 368, StandWidth = 512, StandHeight = 240;
    [JsonRequired] public int Version { get; init; } = 1;
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Name { get; init; } = "";
    public const int AuthorLimit = 64, DescriptionLimit = 500;
    public string Author { get; init; } = "";
    public string Description { get; init; } = "";
    public string Music { get; init; } = "";

    public bool Matches(string query) =>
        Name.Contains(query, StringComparison.OrdinalIgnoreCase) || Author.Contains(query, StringComparison.OrdinalIgnoreCase) ||
        Description.Contains(query, StringComparison.OrdinalIgnoreCase);

    public static bool ValidCredits(string? author, string? description) =>
        author is { Length: <= AuthorLimit } && !author.Any(char.IsControl) &&
        description is { Length: <= DescriptionLimit } && !description.Any(c => char.IsControl(c) && c != '\n');
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public StadiumAmbience? Ambience { get; init; }
    [JsonIgnore] public StadiumAmbience Sound => Ambience ?? new StadiumAmbience(
        Objects.Any(o => !o.Hidden && (o.Kind == StadiumObjectKind.Drum || o.Crowd?.Enabled == true)));
    public StadiumWeather? Weather { get; init; }
    public int Pattern { get; init; }
    [JsonRequired] public byte[] Colours { get; init; } = new byte[6];
    [JsonRequired] public byte[] Field { get; init; } = new byte[PitchWidth * PitchHeight];
    [JsonRequired] public byte[] Stands { get; init; } = new byte[StandWidth * StandHeight];

    public byte[] Tiles { get; init; } = new byte[512 * 128];

    public const int MaxObjects = 64;
    public StadiumObject[] Objects { get; init; } = Array.Empty<StadiumObject>();

    public StadiumFile Copy() => this with { Objects = Objects.Select(o => o.Copy()).ToArray(),
         Tiles = Tiles.ToArray(), Colours = Colours.ToArray(), Field = Field.ToArray(), Stands = Stands.ToArray() };

    internal void Validate()
    {
        static bool Pixels(byte[]? a, int size) => a != null && a.Length == size && Array.TrueForAll(a, v => v <= 64);
        if (Version != 1 || Id == Guid.Empty || string.IsNullOrWhiteSpace(Name) || Name.Length > 40 || Name.Any(char.IsControl)
            || Music is not { Length: <= 64 } || Pattern is < 0 or > 3 || !Pixels(Colours, 6)
            || !Pixels(Tiles, 512 * 128) || !Pixels(Field, PitchWidth * PitchHeight) || !Pixels(Stands, StandWidth * StandHeight))
            throw new InvalidDataException("Invalid stadium file");
        if (!ValidCredits(Author, Description)) throw new InvalidDataException("Invalid stadium author or description");
        if (Objects == null || Objects.Length > MaxObjects || Objects.Any(o => o == null || !o.Valid()))
            throw new InvalidDataException("Invalid stadium object");
        foreach (bool stands in new[] { false, true })
        {
            var layers = Objects.Where(o => o.Stands == stands).ToArray();
            foreach (var item in layers.Where(o => o.Group != null))
            {
                var group = Array.FindAll(layers, o => o.Group == item.Group);
                int start = Array.IndexOf(layers, group[0]);
                if (group.Any(o => o.Locked != item.Locked || o.Hidden != item.Hidden) ||
                    layers.Skip(start).Take(group.Length).Any(o => o.Group != item.Group))
                    throw new InvalidDataException("Inconsistent stadium group");
            }
        }
        if (Ambience is { } a && (a.Crowd is < 0 or > 100 || a.Chant is < 0 or > 100 || a.Drum is < 0 or > 100))
            throw new InvalidDataException("Invalid stadium ambience");
        if (Weather is { } w && (!Enum.IsDefined(w.Surface) || w.Rain is < 0 or > 4 || w.Wind is < 0 or > 4
            || w.Lightning is < 0 or > 3 || w.Tornado is < 0 or > 3))
            throw new InvalidDataException("Invalid stadium weather");
    }
}

/// <summary>Local artwork is independent of pack manifests and server downloads.</summary>
public sealed partial class StadiumLibrary
{
    private Dictionary<string, Guid> _defaults = new(StringComparer.Ordinal);
    private readonly Dictionary<Guid, StadiumFile> _designs = new();
    internal const int DesignLimit = 34 * 1024 * 1024;
    private readonly string _mods, _folder, _selection;
    private bool _canAssign = true;
    public List<string> Errors { get; } = new();
    public IReadOnlyList<StadiumFile> Designs => _designs.Values.OrderBy(d => d.Name, StringComparer.OrdinalIgnoreCase).ToArray();
    public static bool FileError(Exception e) => e is IOException or UnauthorizedAccessException or InvalidDataException or JsonException;

    public StadiumLibrary(string mods)
    {
        _mods = mods;
        _folder = Path.Combine(mods, "Stadiums");
        _selection = Path.Combine(_folder, "selection.json");
        if (!Directory.Exists(_folder)) return;
        try
        {
            foreach (string file in Directory.EnumerateFiles(_folder, "*.stadium.json"))
            {
                try
                {
                    var design = Read<StadiumFile>(file);
                    design.Validate();
                    if (!Path.GetFileName(file).Equals(FileName(design.Id), StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("Unexpected stadium ID");
                    if (!_designs.TryAdd(design.Id, design)) throw new InvalidDataException("Duplicate stadium ID");
                }
                catch (Exception e) when (FileError(e)) { Errors.Add($"{Path.GetFileName(file)}: {e.Message}"); }
            }
            if (File.Exists(_selection)) _defaults = Read<Dictionary<string, Guid>>(_selection);
        }
        catch (Exception e) when (FileError(e)) { _canAssign = false; Errors.Add(e.Message); }
    }

    private static string FileName(Guid id) => $"{id:N}.stadium.json";
    internal static T Read<T>(string file) where T : class
    {
        using var stream = File.OpenRead(file);
        // Allow base64 for 64 full-resolution pictures, both paint layers and metadata.
        long limit = (typeof(T) == typeof(StadiumFile) || typeof(T) == typeof(StadiumPreset)) ? DesignLimit : 1024 * 1024;
        if (stream.Length > limit) throw new InvalidDataException("Stadium file too large");
        return JsonSerializer.Deserialize<T>(stream) ?? throw new InvalidDataException("Empty stadium file");
    }

    public StadiumFile? For(string homeTeam = "") =>
        _designs.GetValueOrDefault(_defaults.GetValueOrDefault(homeTeam)) ??
        _designs.GetValueOrDefault(_defaults.GetValueOrDefault(""));

    public void Save(StadiumFile design)
    {
        design.Validate();
        if (_designs.Values.Any(s => s.Id != design.Id && StringComparer.OrdinalIgnoreCase.Equals(s.Name, design.Name)))
            throw new InvalidDataException("Choose a unique stadium name");
        Directory.CreateDirectory(_folder);
        string file = Path.Combine(_folder, FileName(design.Id));
        if (!_designs.ContainsKey(design.Id) && File.Exists(file)) throw new IOException("Stadium file already exists");
        byte[] json = JsonSerializer.SerializeToUtf8Bytes(design);
        if (json.Length > DesignLimit) throw new InvalidDataException("Stadium file too large");
        MusicLibrary.Write(file, json, _designs.ContainsKey(design.Id));
        _designs[design.Id] = design.Copy();
    }

    public void Assign(string team, Guid? id)
    {
        if (!_canAssign) throw new InvalidDataException("Check Stadiums/selection.json");
        var next = new Dictionary<string, Guid>(_defaults);
        if (id == null) next.Remove(team);
        else if (_designs.ContainsKey(id.Value)) next[team] = id.Value;
        else throw new InvalidDataException("Save the stadium first");
        Directory.CreateDirectory(_folder);
        Write(_selection, next);
        _defaults = next;
    }

    public void Remove(Guid id)
    {
        if (!_designs.ContainsKey(id)) return;
        File.Delete(Path.Combine(_folder, FileName(id)));
        _designs.Remove(id);
    }

    internal static void Write<T>(string file, T value)
    {
        string temporary = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllBytes(temporary, JsonSerializer.SerializeToUtf8Bytes(value));
            File.Move(temporary, file, true);
        }
        finally { File.Delete(temporary); }
    }
}
