using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using Godot;
using Kunio.Client.Boot;
using Kunio.Game.Audio;
using Kunio.Game.Content.Packs;
using Kunio.Game.Content.Text;

namespace Kunio.Client.Audio;

public sealed record Song(byte Tune, string Name, MusicTrack? Track = null)
{
    public string Key => Track?.Id ?? $"nes-{Tune}";
}

public sealed class MusicPreferences
{
    public HashSet<string> Stars { get; set; } = new();
    public Dictionary<string, string> Assignments { get; set; } = new();
    public string Last { get; set; } = "";
    public int Music { get; set; } = 100;
    public int Stands { get; set; } = 65;
    public int Effects { get; set; } = 100;
}

internal static class Soundtrack
{
    private static string PreferencesPath => ProjectSettings.GlobalizePath("user://music.json");
    private static MusicLibrary? _library;
    internal static MusicLibrary Library => _library ??= new MusicLibrary(RomPicker.ModsFolder());
    // Resolve the catalog outside the client tick, including for guests who skip the picker.
    internal static Action PrepareLibrary(string mods)
    {
        if (_library != null) return () => { };
        return () => System.Threading.LazyInitializer.EnsureInitialized(ref _library, () => new MusicLibrary(mods));
    }
    internal static readonly MusicPreferences Preferences = Load();
    private static bool _resolved;
    internal static void Reload(string mods) => _library = new MusicLibrary(mods);

    private static bool Smoke => OS.GetCmdlineUserArgs().Any(arg => arg.StartsWith("--smoke", StringComparison.Ordinal));

    private static MusicPreferences Load()
    {
        try
        {
            if (!Smoke && File.Exists(PreferencesPath) && JsonSerializer.Deserialize<MusicPreferences>(File.ReadAllBytes(PreferencesPath))
                is { Stars: not null, Assignments: not null, Music: >= 0 and <= 100, Effects: >= 0 and <= 100, Stands: >= 0 and <= 100 } p) return p;
        }
        catch (Exception e) when (MusicLibrary.IsFileError(e)) { GD.PushWarning(e.Message); }
        return new();
    }

    internal static void Save()
    {
        if (Smoke) return;
        try { MusicLibrary.Write(PreferencesPath, JsonSerializer.SerializeToUtf8Bytes(Preferences)); }
        catch (Exception e) when (MusicLibrary.IsFileError(e)) { GD.PushWarning(e.Message); }
    }

    internal static List<Song> Songs(Strings text, bool extra)
    {
        var list = new List<Song>();
        for (int i = 1; i < T358Music.List.Length; i++)
        {
            byte tune = T358Music.List[i];
            if (extra || tune < 0x51)
                list.Add(new Song(tune, i < 6 ? text.Format("music.romhack", i) : text[$"music.tune{i-6}"]));
        }
        list.AddRange(Library.Tracks.Values.Select(t => new Song(4, t.Name, t)));
        return list;
    }

    internal static string Assigned(string cue)
    {
        string? value = Preferences.Assignments.GetValueOrDefault(cue);
        return value != null && Library.Tracks.ContainsKey(value) ? value : "";
    }

    internal static IsolatedNsf OpenOnline(MusicTrack track, bool loop = false)
    {
        var library = Library;
        var worker = new System.Diagnostics.ProcessStartInfo();
        if (OS.HasFeature("editor"))
        {
            string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), ".."));
            string main = Directory.GetParent(root)?.Name == ".worktrees" ? Directory.GetParent(root)!.Parent!.FullName : root;
            worker.FileName = Path.Combine(main, ".tools", "dotnet", "dotnet.exe");
            worker.ArgumentList.Add(Path.Combine(root, "src", "Kunio.Nsf", "bin", "Release", "net8.0", "Kunio.Nsf.dll"));
        }
        else worker.FileName = Path.Combine(Path.GetDirectoryName(OS.GetExecutablePath())!, "Kunio.Nsf.exe");
        worker.ArgumentList.Add(System.Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture));
        // The optional smoke substitutes an invalid payload after a valid lobby choice.
        bool badFile = Net.NetSmoke.InvalidNsf;
        return new IsolatedNsf(worker, () => badFile ? new byte[129] : library.Read(track),
            track.Number, track.Seconds, loop || track.Loop);
    }

    internal static NsfPlayer Open(byte[] data, MusicTrack track, bool loop = false)
    {
        if (!_resolved)
        {
            NativeLibrary.SetDllImportResolver(typeof(NsfPlayer).Assembly, (name, _, _) =>
            {
                if (name != NsfPlayer.Library) return IntPtr.Zero;
                string dir = Path.GetDirectoryName(OS.GetExecutablePath())!;
                if (OS.HasFeature("editor"))
                {
                    dir = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), ".."));
                    if (Directory.GetParent(dir)?.Name == ".worktrees") dir = Directory.GetParent(dir)!.Parent!.FullName;
                    dir = Path.Combine(dir, "artifacts", "gme-0.6.4");
                }
                return NativeLibrary.Load(Path.Combine(dir, name + ".dll"));
            });
            _resolved = true;
        }
        return new NsfPlayer(data, track.Number, loop || track.Loop, track.Seconds);
    }

    internal static bool Error(Exception e) => MusicLibrary.IsFileError(e) || e is DllNotFoundException
        or EntryPointNotFoundException or BadImageFormatException or ArgumentException;
}
