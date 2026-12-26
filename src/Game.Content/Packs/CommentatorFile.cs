using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Kunio.Game.Content.Text;

namespace Kunio.Game.Content.Packs;

/// <summary>Empty lines keep the localized match call. Art and text are independent overrides.</summary>
public sealed record CommentatorCue(string First, string Second, int Ticks, StadiumAnimation? Portrait = null)
{
    public const int Cells = 8, MaxTicks = 600, Width = 20, Height = 22;

    public bool ValidText(PixelFont font) =>
        First != null && Second != null && (First.Length != 0 || Second.Length == 0) &&
        ValidRow(First, font) && ValidRow(Second, font);

    private static bool ValidRow(string row, PixelFont font) =>
        row.Length <= Cells && (row.Length == 0 || !string.IsNullOrWhiteSpace(row)) &&
        row.All(c => !char.IsControl(c) && !char.IsSurrogate(c) && (c == ' ' || font.Covers(c.ToString())));

    internal bool Valid(PixelFont font) => Ticks is >= 1 and <= MaxTicks && ValidText(font) &&
        (Portrait == null || Portrait is { Width: Width, Height: Height, Trigger: ClipTrigger.Always } && Portrait.Valid());
}

/// <summary>Local presentation preferences. This file is outside the manifest-based mod set.</summary>
public sealed class CommentatorFile
{
    public const int MaxCues = 12, MaxVariants = 8;
    private const int MaxBytes = 12 * 1024 * 1024;
    public int Version { get; init; } = 1;
    public Dictionary<string, CommentatorCue[]> Reactions { get; init; } = new();
    public Dictionary<string, CommentatorCue[][]> Alternatives { get; init; } = new();

    public CommentatorCue[][] Variants(string key) => !Reactions.TryGetValue(key, out var first)
        ? [] : [first, .. Alternatives.GetValueOrDefault(key) ?? []];

    public void SetVariants(string key, CommentatorCue[][] variants)
    {
        if (variants.Length == 0) Reactions.Remove(key);
        else Reactions[key] = variants[0];
        if (variants.Length > 1) Alternatives[key] = variants[1..];
        else Alternatives.Remove(key);
    }

    private void Validate(PixelFont font, IReadOnlySet<string> events)
    {
        if (Version is not (1 or 2) || Reactions == null || Alternatives == null)
            throw new InvalidDataException("Invalid commentator file");
        foreach (var (key, extra) in Alternatives)
            if (!Reactions.ContainsKey(key) || extra == null || extra.Length is < 1 or >= MaxVariants)
                throw new InvalidDataException($"Invalid commentator variants ({key})");
        foreach (string key in Reactions.Keys)
            if (!events.Contains(key) || Variants(key).Any(cues => cues == null || cues.Length is < 1 or > MaxCues ||
                cues.Any(c => c == null || !c.Valid(font))))
                throw new InvalidDataException($"Invalid commentator reaction ({key})");
    }

    private static string FileName(string mods) => Path.Combine(mods, "commentator.json");

    public static CommentatorFile Load(string mods, PixelFont font, IReadOnlySet<string> events)
    {
        string path = FileName(mods);
        if (!File.Exists(path)) return new();
        using var stream = File.OpenRead(path);
        if (stream.Length > MaxBytes) throw new InvalidDataException("Commentator file too large");
        var file = JsonSerializer.Deserialize<CommentatorFile>(stream) ?? throw new InvalidDataException("Empty commentator file");
        file.Validate(font, events);
        return file;
    }

    public void Save(string mods, PixelFont font, IReadOnlySet<string> events)
    {
        Validate(font, events);
        // Single sequences stay compatible with the original editor. Older editors refuse
        // version 2 instead of silently dropping the extra sequences on save.
        byte[] data = Alternatives.Count == 0
            ? JsonSerializer.SerializeToUtf8Bytes(new { Version = 1, Reactions })
            : JsonSerializer.SerializeToUtf8Bytes(new { Version = 2, Reactions, Alternatives });
        if (data.Length > MaxBytes) throw new InvalidDataException("Commentator file too large");
        Directory.CreateDirectory(mods);
        MusicLibrary.Write(FileName(mods), data);
    }
}
