using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace Kunio.Game.Content.Packs;

public static class NsfCollection
{
    // Adjacent playlists only supply metadata. Never open a path taken from a playlist.
    public static IEnumerable<MusicTrack> Songs(string path, NsfSource source, bool bulk = false)
    {
        string list = Path.ChangeExtension(path, ".m3u");
        var names = new Dictionary<int, (string Name, int Seconds)>();
        if (File.Exists(list) && new FileInfo(list).Length <= 1024 * 1024)
        {
            string prefix = Path.GetFileName(path) + "::NSF,";
            foreach (string line in File.ReadLines(list))
            {
                if (!line.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
                string[] fields = line[prefix.Length..].Replace("\\,", "\u001f").Split(',');
                if (fields.Length < 2 || !int.TryParse(fields[0], out int n) || n < 1 || n > source.Count) continue;
                string name = fields[1].Replace('\u001f', ',').Trim();
                string[] parts = name.Split(" - ", 3);
                if (parts.Length == 3 && parts[0] == source.Title && parts[1] == source.Author) name = parts[2];
                if (string.IsNullOrWhiteSpace(name)) continue;
                int seconds = 180;
                if (fields.Length > 2 && TimeSpan.TryParseExact(fields[2], new[] { @"h\:mm\:ss\.FFF", @"h\:mm\:ss", @"m\:ss" },
                        CultureInfo.InvariantCulture, out var time) && time.TotalSeconds is > 0 and <= 3600)
                    seconds = (int)Math.Ceiling(time.TotalSeconds);
                names.TryAdd(n, (name, seconds));
            }
        }
        string title = source.Title.Length > 90 ? source.Title[..90] : source.Title;
        for (int n = 1; n <= source.Count; n++)
        {
            bool listed = names.TryGetValue(n, out var entry);
            string name = listed ? entry.Name : $"{title} {n:D2}";
            yield return new MusicTrack(source.Hash, n, name.Length > 100 ? name[..100] : name, source.Title, source.Author,
                Seconds: listed ? entry.Seconds : 180, Visible: listed || !bulk, Random: listed || !bulk);
        }
    }

    public static (int Added, List<string> Errors) Import(string folder, MusicLibrary library)
    {
        var seen = library.Tracks.Keys.ToHashSet();
        var errors = new List<string>();
        int added = 0;
        var options = new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint };
        foreach (string file in Directory.EnumerateFiles(folder, "*.nsf", options))
        {
            try
            {
                var source = NsfSource.Read(file);
                var edits = Songs(file, source, true).Where(t => !seen.Contains(t.Id) && !library.Owned(t.Id)).ToArray();
                if (edits.Length == 0) continue;
                library.Save(source, edits);
                foreach (var t in edits) seen.Add(t.Id);
                added += edits.Length;
            }
            catch (Exception e) when (MusicLibrary.IsFileError(e)) { errors.Add($"{Path.GetFileName(file)} — {e.Message}"); }
        }
        return (added, errors);
    }
}
