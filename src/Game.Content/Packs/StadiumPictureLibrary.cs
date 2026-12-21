using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Kunio.Game.Content.Packs;

public sealed record StadiumPictureEntry(Guid Id, string Name, StadiumPicture Picture);

/// <summary>Editor-only, reusable sources. Stadium files always embed their own pixels.</summary>
public sealed class StadiumPictureLibrary
{
    public const int MaxName = 60;
    private readonly string _folder;
    private readonly Dictionary<Guid, StadiumPictureEntry> _entries = new();
    public List<string> Errors { get; } = new();
    public IReadOnlyList<StadiumPictureEntry> Entries =>
        _entries.Values.OrderBy(e => e.Name, StringComparer.OrdinalIgnoreCase).ThenBy(e => e.Id).ToArray();

    public StadiumPictureLibrary(string mods)
    {
        _folder = Path.Combine(mods, "Stadiums", "Pictures");
        if (!Directory.Exists(_folder)) return;
        try
        {
            foreach (string file in Directory.EnumerateFiles(_folder, "*.picture.json"))
            {
                try
                {
                    var item = StadiumLibrary.Read<StadiumPictureEntry>(file);
                    if (item.Id == Guid.Empty || !ValidName(item.Name) || item.Picture == null ||
                        !Path.GetFileName(file).Equals(FileName(item.Id), StringComparison.Ordinal) ||
                        !_entries.TryAdd(item.Id, item))
                        throw new InvalidDataException("Invalid library picture");
                }
                catch (Exception e) when (StadiumLibrary.FileError(e)) { Errors.Add($"{Path.GetFileName(file)}: {e.Message}"); }
            }
        }
        catch (Exception e) when (StadiumLibrary.FileError(e)) { Errors.Add(e.Message); }
    }

    private static string FileName(Guid id) => $"{id:N}.picture.json";
    private static bool ValidName(string name) =>
        !string.IsNullOrWhiteSpace(name) && name.Length <= MaxName && !name.Any(char.IsControl);
    private bool Taken(string name, Guid except = default) =>
        _entries.Values.Any(e => e.Id != except && StringComparer.OrdinalIgnoreCase.Equals(e.Name, name));

    public StadiumPictureEntry Add(string name, StadiumPicture picture)
    {
        ArgumentNullException.ThrowIfNull(picture);
        foreach (var item in _entries.Values)
            if (item.Picture.Width == picture.Width && item.Picture.Height == picture.Height &&
                item.Picture.Pixels.Span.SequenceEqual(picture.Pixels.Span)) return item;
        name = name.Trim();
        if (name.Length > MaxName) name = name[..MaxName];
        if (!ValidName(name)) throw new InvalidDataException("Invalid picture name");
        string unique = name;
        for (int i = 2; Taken(unique); i++)
        {
            string suffix = $" ({i})";
            unique = name[..Math.Min(name.Length, MaxName - suffix.Length)] + suffix;
        }
        return Save(new StadiumPictureEntry(Guid.NewGuid(), unique, picture));
    }

    public StadiumPictureEntry Rename(Guid id, string name)
    {
        name = name.Trim();
        if (!ValidName(name) || Taken(name, id)) throw new InvalidDataException("Choose a unique picture name");
        if (!_entries.TryGetValue(id, out var item)) throw new InvalidDataException("Unknown picture");
        return Save(item with { Name = name });
    }

    private StadiumPictureEntry Save(StadiumPictureEntry item)
    {
        Directory.CreateDirectory(_folder);
        StadiumLibrary.Write(Path.Combine(_folder, FileName(item.Id)), item);
        return _entries[item.Id] = item;
    }

    public void Remove(Guid id)
    {
        if (!_entries.ContainsKey(id)) return;
        File.Delete(Path.Combine(_folder, FileName(id)));
        _entries.Remove(id);
    }
}
