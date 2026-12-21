using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Kunio.Game.Content.Packs;

public sealed record StadiumPreset(Guid Id, string Name, StadiumObject Item)
{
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
        return source with { Stands = stands, Width = width, Height = height, X = Math.Clamp(x, 0, w - width),
            Y = Math.Clamp(y, 0, h - height), Picture = source.Picture?.FitInside(w, h) };
    }
}

/// <summary>Each user template is an independent editable object. Built-ins are supplied by the editor.</summary>
public sealed class StadiumObjectLibrary
{
    private readonly string _folder;
    private readonly Dictionary<Guid, StadiumPreset> _saved = new();
    public IEnumerable<StadiumPreset> Entries => _saved.Values.OrderBy(e => e.Name, StringComparer.OrdinalIgnoreCase)
        .Select(e => e with { Item = e.Item.Copy() });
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
                    var p = StadiumLibrary.Read<StadiumPreset>(file);
                    if (p.Id == Guid.Empty || !ValidName(p.Name) || p.Item == null || !p.Item.Valid() ||
                        Path.GetFileName(file) != FileName(p.Id) || !_saved.TryAdd(p.Id, p))
                        throw new InvalidDataException("Invalid stadium object template");
                }
                catch (Exception e) when (StadiumLibrary.FileError(e)) { Errors.Add($"{Path.GetFileName(file)} — {e.Message}"); }
        }
        catch (Exception e) when (StadiumLibrary.FileError(e)) { Errors.Add(e.Message); }
    }

    private static string FileName(Guid id) => $"{id:N}.object.json";
    private static bool ValidName(string name) => !string.IsNullOrWhiteSpace(name) && name.Length <= 60 && !name.Any(char.IsControl);

    public Guid Add(string name, StadiumObject item)
    {
        name = name.Trim();
        if (!ValidName(name) || !item.Valid()) throw new InvalidDataException("Invalid name or object");
        if (_saved.Values.Any(e => string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("Choose a unique name");
        var p = new StadiumPreset(Guid.NewGuid(), name, item.Copy());
        Directory.CreateDirectory(_folder);
        StadiumLibrary.Write(Path.Combine(_folder, FileName(p.Id)), p);
        _saved.Add(p.Id, p);
        return p.Id;
    }

    public void Remove(Guid id)
    {
        if (!_saved.ContainsKey(id)) return;
        File.Delete(Path.Combine(_folder, FileName(id)));
        _saved.Remove(id);
    }
}
