using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Kunio.Game.Content.Packs;

public sealed record StadiumPreset(Guid Id, string Name, StadiumObject Item)
{
    // Keep Item as the first layer so existing single-object files remain readable.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public StadiumObject[]? Extra { get; init; }
    [JsonIgnore] public int Count => 1 + (Extra?.Length ?? 0);
    public IEnumerable<StadiumObject> Layers() => (Extra ?? []).Prepend(Item);

    internal StadiumPreset Map(Func<StadiumObject, StadiumObject> transform) =>
        this with { Item = transform(Item), Extra = Extra?.Select(transform).ToArray() };

    // Scale the bounding box once, preserving relative positions and draw order across maps.
    public StadiumObject[] PlaceAll(bool stands, string group)
    {
        if (Count == 1) return [Place(stands)];
        if (string.IsNullOrEmpty(group) || !StadiumLayers.ValidName(group)) throw new ArgumentException(nameof(group));
        int w = stands ? StadiumFile.StandWidth : StadiumFile.PitchWidth;
        int h = stands ? StadiumFile.StandHeight : StadiumFile.PitchHeight;
        int left = Layers().Min(o => o.X), top = Layers().Min(o => o.Y);
        int width = Layers().Max(o => o.X + o.Width) - left, height = Layers().Max(o => o.Y + o.Height) - top;
        var (numerator, denominator) = width <= w && height <= h ? (1, 1) :
            width * h > height * w ? (w, width) : (h, height);
        int Fit(int size) => (size * numerator + denominator / 2) / denominator;
        int x = Item.Stands == stands ? left : Math.Max(0, ((stands ? 288 : w) - Fit(width)) / 2);
        int y = Item.Stands == stands ? top : stands ? Math.Max(0, 144 - Fit(height)) : 0;
        return Layers().Select(o =>
        {
            int ow = Math.Max(o.Minimum, Fit(o.Width)), oh = Math.Max(o.Minimum, Fit(o.Height));
            return o.Copy() with { Timeline = o.Timeline?.Scale(numerator, denominator), Group = group, Hidden = false, Locked = false, Stands = stands,
                X = Math.Min(w - ow, x + Fit(o.X - left)), Y = Math.Min(h - oh, y + Fit(o.Y - top)),
                Width = ow, Height = oh, Picture = o.Picture?.FitInside(w, h) };
        }).ToArray();
    }

    public StadiumObject Place(bool stands)
    {
        int w = stands ? StadiumFile.StandWidth : StadiumFile.PitchWidth;
        int h = stands ? StadiumFile.StandHeight : StadiumFile.PitchHeight;
        var source = Item.Copy() with { Group = null, Hidden = false, Locked = false };
        int width = Math.Min(w, source.Width), height = Math.Min(h, source.Height);
        // Keep the original bounds on the same layer. On the other map use the crowd or sideline.
        if ((source.Picture != null || source.Animation != null) && (width != source.Width || height != source.Height))
        {
            if (source.Width * height > source.Height * width)
                height = Math.Max(1, (source.Height * width + source.Width / 2) / source.Width);
            else width = Math.Max(1, (source.Width * height + source.Height / 2) / source.Height);
        }
        int x = source.Stands == stands ? source.X : ((stands ? 288 : w) - width) / 2;
        int y = source.Stands == stands ? source.Y : stands ? 144 - height : 0;
        return source with { Stands = stands, Width = width, Height = height,
            Timeline = source.Width == width && source.Height == height ? source.Timeline :
                source.Width * height > source.Height * width ? source.Timeline?.Scale(width, source.Width) :
                source.Timeline?.Scale(height, source.Height), X = Math.Clamp(x, 0, w - width),
            Y = Math.Clamp(y, 0, h - height), Picture = source.Picture?.FitInside(w, h) };
    }
}

/// <summary>Each user template is an independent editable object. Built-ins are supplied by the editor.</summary>
public sealed class StadiumObjectLibrary
{
    private readonly string _folder;
    private readonly Dictionary<Guid, StadiumPreset> _saved = new();
    public IEnumerable<StadiumPreset> Entries => _saved.Values.OrderBy(e => e.Name, StringComparer.OrdinalIgnoreCase)
        .Select(e => e.Map(o => o.Copy()));
    public List<string> Errors { get; } = new();

    public StadiumObjectLibrary(string mods)
    {
        _folder = Path.Combine(mods, "Stadiums", "Objects");
        if (!Directory.Exists(_folder)) return;
        try
        {
            foreach (string file in Directory.EnumerateFiles(_folder, "*.object.json"))
                try
                {
                    var p = Read(file);
                    if (Path.GetFileName(file) != FileName(p.Id) || !_saved.TryAdd(p.Id, p))
                        throw new InvalidDataException("Invalid stadium object template");
                }
                catch (Exception e) when (StadiumLibrary.FileError(e)) { Errors.Add($"{Path.GetFileName(file)} — {e.Message}"); }
        }
        catch (Exception e) when (StadiumLibrary.FileError(e)) { Errors.Add(e.Message); }
    }

    private static string FileName(Guid id) => $"{id:N}.object.json";
    private static bool ValidName(string name) => !string.IsNullOrWhiteSpace(name) && name.Length <= 60 && !name.Any(char.IsControl);

    private static void Validate(StadiumPreset p)
    {
        if (!ValidName(p.Name) || p.Item == null || p.Count > StadiumFile.MaxObjects ||
            p.Layers().Any(o => o == null || o.Stands != p.Item.Stands || !o.Valid()))
            throw new InvalidDataException("Invalid stadium object or group");
    }

    private static StadiumPreset Read(string path)
    {
        var p = StadiumLibrary.Read<StadiumPreset>(path);
        Validate(p);
        if (p.Id == Guid.Empty) throw new InvalidDataException("Missing object ID");
        return p;
    }

    private static void Write(string path, StadiumPreset p, bool overwrite)
    {
        Validate(p);
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(p);
        if (bytes.Length > StadiumLibrary.DesignLimit) throw new InvalidDataException("Object too large");
        MusicLibrary.Write(path, bytes, overwrite);
    }

    private bool Taken(string name, Guid except = default) => _saved.Values.Any(e =>
        e.Id != except && string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase));

    public Guid Add(string name, StadiumObject item) => AddLayers(name, [item]);

    public Guid AddLayers(string name, StadiumObject[] items, Func<string, byte[]?>? emblem = null)
    {
        if (items.Length is < 1 or > StadiumFile.MaxObjects) throw new InvalidDataException("Invalid layer count");
        var p = new StadiumPreset(Guid.NewGuid(), name.Trim(), items[0]) { Extra = items.Length > 1 ? items[1..] : null };
        Validate(p);
        if (Taken(p.Name)) throw new InvalidDataException("Choose a unique name");
        p = p.Map(o => (emblem == null ? o : StadiumArchive.Portable(o, emblem)).Copy());
        Directory.CreateDirectory(_folder);
        Write(Path.Combine(_folder, FileName(p.Id)), p, false);
        _saved.Add(p.Id, p);
        return p.Id;
    }

    public void Rename(Guid id, string name)
    {
        name = name.Trim();
        if (!_saved.TryGetValue(id, out var saved) || Taken(name, id)) throw new InvalidDataException("Choose a unique name");
        var p = saved with { Name = name };
        Write(Path.Combine(_folder, FileName(id)), p, true);
        _saved[id] = p;
    }

    public void Export(string path, StadiumPreset preset, Func<string, byte[]?> emblem)
    {
        if (string.Equals(Path.GetDirectoryName(Path.GetFullPath(path)), Path.GetFullPath(_folder),
                StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Choose a destination outside the managed object library");
        Validate(preset);
        var copy = preset.Map(o => StadiumArchive.Portable(o, emblem)) with { Id = Guid.NewGuid() };
        Write(path, copy, true);
    }

    public Guid Import(string path)
    {
        var p = Read(path);
        string name = p.Name.Trim();
        for (int i = 2; Taken(name); i++)
        {
            string suffix = $" ({i})";
            int end = Math.Min(p.Name.Length, 60 - suffix.Length);
            if (char.IsHighSurrogate(p.Name[end - 1])) end--;
            name = p.Name[..end].TrimEnd() + suffix;
        }
        return AddLayers(name, p.Layers().ToArray());
    }

    public void Remove(Guid id)
    {
        if (!_saved.ContainsKey(id)) return;
        File.Delete(Path.Combine(_folder, FileName(id)));
        _saved.Remove(id);
    }
}
