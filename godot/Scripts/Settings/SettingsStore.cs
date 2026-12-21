using System;
using Godot;

namespace Kunio.Client.Settings;

/// <summary>
/// Loads and saves <see cref="ClientSettings"/> in <c>user://settings.cfg</c>: sections <c>video</c>, <c>audio</c>
/// (only <c>master_volume</c>; the rest of that section belongs to E4.6.c), <c>interface</c> (<c>language</c>, E15.a), <c>gameplay</c> and <c>kits</c> (<c>teams</c>: 14 kit picks by team id, "-" for none, E20.h). Every other key and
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
        s.FpsCap = (int)c.GetValue("video", "fps_cap", s.FpsCap);
        s.SpriteLimit = (bool)c.GetValue("video", "sprite_limit", s.SpriteLimit);
        s.MasterVolume = (int)c.GetValue("audio", "master_volume", s.MasterVolume);
        s.SimulationFps = (int)c.GetValue("gameplay", "simulation_fps", s.SimulationFps);
        s.TapBuffer = (bool)c.GetValue("gameplay", "tap_buffer", s.TapBuffer);
        s.ShotRule = Enum<Kunio.Game.Core.Flow.ShotRule>(c, "gameplay", "super_shots", s.ShotRule);
        s.SkillRule = Enum<Kunio.Game.Core.Flow.SkillRule>(c, "gameplay", "skills", s.SkillRule);   // E32.f
        s.Referee = (bool)c.GetValue("network", "referee", s.Referee);
        s.Language = c.GetValue("interface", "language", s.Language).AsString();
        string[] kits = c.GetValue("kits", "teams", "").AsString().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < kits.Length && i < ClientSettings.KitTeams; i++) s.Kits[i] = kits[i] == "-" ? "" : kits[i];
        s.Validate();
        return s;
    }

    public void Save(ClientSettings settings)
    {
        if (settings is null) throw new ArgumentNullException(nameof(settings));
        ClientSettings s = settings.Clone();
        s.Validate();
        var c = new ConfigFile();
        c.Load(Path);                                                           // keep the other sections and keys
        c.SetValue("video", "window_mode", Name(s.WindowMode));
        c.SetValue("video", "window_width", s.WindowWidth);
        c.SetValue("video", "window_height", s.WindowHeight);
        c.SetValue("video", "integer_scaling", s.IntegerScaling);
        c.SetValue("video", "aspect", Name(s.Aspect));
        c.SetValue("video", "screen", Name(s.Screen));
        c.SetValue("video", "filter", Name(s.Filter));
        c.SetValue("video", "vsync", s.VSync);
        c.SetValue("video", "fps_cap", s.FpsCap);
        c.SetValue("video", "sprite_limit", s.SpriteLimit);
        c.SetValue("audio", "master_volume", s.MasterVolume);
        c.SetValue("gameplay", "simulation_fps", s.SimulationFps);
        c.SetValue("gameplay", "tap_buffer", s.TapBuffer);
        c.SetValue("gameplay", "super_shots", Name(s.ShotRule));
        c.SetValue("gameplay", "skills", Name(s.SkillRule));
        c.SetValue("network", "referee", s.Referee);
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
