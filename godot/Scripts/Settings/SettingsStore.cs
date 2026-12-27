using System;
using Godot;

namespace Kunio.Client.Settings;

/// <summary>
/// Loads and saves <see cref="ClientSettings"/> in <c>user://settings.cfg</c>: sections <c>video</c>, <c>audio</c>
/// (only <c>master_volume</c>), <c>interface</c> (language and commentator), <c>gameplay</c> and <c>kits</c>
/// (<c>teams</c>: 14 kit picks by team id, "-" for none, E20.h). Every other key and
/// section (<c>rom</c>, <c>input</c>, ...) is kept: the file is loaded, our keys are set, the file is saved.
/// Values are stored as names (<c>window_mode = "windowed"</c>) so the file stays readable and hand-editable; unknown
/// or invalid values fall back through <see cref="ClientSettings.Validate"/>.
/// </summary>
public sealed class SettingsStore
{
    public const string DefaultPath = "user://settings.cfg";

    public SettingsStore(string path = DefaultPath) => Path = path;

    public string Path { get; }

    public ClientSettings Load() => Load(out _);

    // A scene can read its input bindings and boot paths from this same snapshot.
    internal ClientSettings Load(out ConfigFile c)
    {
        var s = new ClientSettings();
        c = new ConfigFile();
        if (c.Load(Path) != Error.Ok) return s;
        s.WindowMode = Enum<WindowMode>(c, "video", "window_mode", s.WindowMode);
        s.WindowWidth = (int)c.GetValue("video", "window_width", s.WindowWidth);
        s.WindowHeight = (int)c.GetValue("video", "window_height", s.WindowHeight);
        s.IntegerScaling = (bool)c.GetValue("video", "integer_scaling", s.IntegerScaling);
        s.Aspect = Enum<AspectMode>(c, "video", "aspect", s.Aspect);
        s.Screen = Enum<ScreenFormat>(c, "video", "screen", s.Screen);
        s.Filter = Enum<ScreenFilter>(c, "video", "filter", s.Filter);
        s.VSync = (bool)c.GetValue("video", "vsync", s.VSync);
        s.SmoothCamera = (bool)c.GetValue("video", "smooth_camera", s.SmoothCamera);
        s.SmoothMotion = (bool)c.GetValue("video", "smooth_motion", s.SmoothMotion);
        s.MasterVolume = (int)c.GetValue("audio", "master_volume", s.MasterVolume);
        s.SimulationFps = (int)c.GetValue("gameplay", "simulation_fps", s.SimulationFps);
        s.TapBuffer = (bool)c.GetValue("gameplay", "tap_buffer", s.TapBuffer);
        s.ShotRule = Enum<Kunio.Game.Core.Flow.ShotRule>(c, "gameplay", "super_shots", s.ShotRule);
        s.SeriesHighlights = (bool)c.GetValue("gameplay", "series_highlights", s.SeriesHighlights);
        s.ReplaySeconds = (int)c.GetValue("gameplay", "replay_seconds", s.ReplaySeconds);
        s.ReplaySlowdown = (int)c.GetValue("gameplay", "replay_slowdown", s.ReplaySlowdown);
        s.GoalReplays = (bool)c.GetValue("gameplay", "goal_replays", s.GoalReplays);
        s.SkillRule = Enum<Kunio.Game.Core.Flow.SkillRule>(c, "gameplay", "skills", s.SkillRule);   // E32.f
        s.Commentator = (bool)c.GetValue("interface", "commentator", s.Commentator);
        s.Language = c.GetValue("interface", "language", s.Language).AsString();
        string[] kits = c.GetValue("kits", "teams", "").AsString().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < kits.Length && i < ClientSettings.KitTeams; i++) s.Kits[i] = kits[i] == "-" ? "" : kits[i];
        s.Validate();
        return s;
    }

    // Console reset closes the overlay without the normal Save on Back.
    // Persist only the options already applied to the live window.
    internal void SaveWindow(ClientSettings settings)
    {
        var s = settings.Clone();
        s.Validate();
        var config = new ConfigFile();
        Error read = config.Load(Path);
        if (read != Error.Ok && read != Error.FileNotFound)
        {
            GD.PushWarning($"Cannot read settings for window update ({read})");
            return;
        }
        WriteWindow(config, s);
        Error saved = config.Save(Path);
        if (saved != Error.Ok) GD.PushWarning($"Cannot save window settings ({saved})");
    }

    private static void WriteWindow(ConfigFile c, ClientSettings s)
    {
        c.SetValue("video", "window_mode", Name(s.WindowMode));
        c.SetValue("video", "window_width", s.WindowWidth);
        c.SetValue("video", "window_height", s.WindowHeight);
        c.SetValue("video", "screen", Name(s.Screen));
        c.SetValue("video", "vsync", s.VSync);
        c.SetValue("video", "smooth_camera", s.SmoothCamera);
        c.SetValue("video", "smooth_motion", s.SmoothMotion);
    }

    public void Save(ClientSettings settings)
    {
        if (settings is null) throw new ArgumentNullException(nameof(settings));
        ClientSettings s = settings.Clone();
        s.Validate();
        var c = new ConfigFile();
        c.Load(Path);                                                           // keep the other sections and keys
        WriteWindow(c, s);
        c.SetValue("video", "integer_scaling", s.IntegerScaling);
        c.SetValue("video", "aspect", Name(s.Aspect));
        c.SetValue("video", "filter", Name(s.Filter));
        c.SetValue("audio", "master_volume", s.MasterVolume);
        c.SetValue("gameplay", "simulation_fps", s.SimulationFps);
        c.SetValue("gameplay", "tap_buffer", s.TapBuffer);
        c.SetValue("gameplay", "super_shots", Name(s.ShotRule));
        c.SetValue("gameplay", "series_highlights", s.SeriesHighlights);
        c.SetValue("gameplay", "replay_seconds", s.ReplaySeconds);
        c.SetValue("gameplay", "replay_slowdown", s.ReplaySlowdown);
        c.SetValue("gameplay", "goal_replays", s.GoalReplays);
        c.SetValue("gameplay", "skills", Name(s.SkillRule));
        c.SetValue("interface", "commentator", s.Commentator);
        c.SetValue("interface", "language", s.Language);
        c.SetValue("kits", "teams", string.Join(" ", System.Array.ConvertAll(s.Kits, k => k.Length == 0 ? "-" : k)));   // E20.h: by team id
        Error e = c.Save(Path);
        if (e != Error.Ok) throw new System.IO.IOException($"Cannot save settings to {Path}: {e}.");
    }

    private static string Name<T>(T value) where T : struct, Enum
    {
        string n = value.ToString();
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < n.Length; i++)
        {
            if (i > 0 && char.IsUpper(n[i]) && !char.IsDigit(n[i - 1])) sb.Append('_');
            sb.Append(char.ToLowerInvariant(n[i]));
        }
        return sb.ToString();                                                   // SquarePixels -> square_pixels, Nes8x7 -> nes8x7
    }

    private static T Enum<T>(ConfigFile c, string section, string key, T fallback) where T : struct, Enum
    {
        if (!c.HasSectionKey(section, key)) return fallback;
        string text = c.GetValue(section, key).AsString();
        foreach (T v in System.Enum.GetValues<T>())
            if (Name(v) == text) return v;
        return fallback;
    }
}
