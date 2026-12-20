using System;
using Godot;

namespace Kunio.Client.Input;

/// <summary>
/// Key and joypad bindings of the four NES pads, stored in <c>user://settings.cfg</c> section <c>input</c>
/// (<c>pad0.a = "X"</c>, <c>pad0.joypad = 0</c>; other sections of the file are kept). Joypad value: the n-th connected
/// joypad (connection order), −1 = none. Defaults: pad 0 arrows / X / Z / RightShift / Enter, pad 1 W S A D / G / F /
/// R / T, pads 0..3 the joypads 0..3.
/// </summary>
public sealed class PadBindings
{
    public const string SettingsPath = "user://settings.cfg";
    public const string Section = "input";
    public const int Pads = 4;

    /// <summary>Key per pad and bit (index = position in <see cref="PadBits.All"/>); <see cref="Key.None"/> = unbound.</summary>
    public Key[,] Keys { get; } = new Key[Pads, 8];

    /// <summary>Joypad slot per pad: n = the n-th connected joypad, −1 = none.</summary>
    public int[] Joypad { get; } = { 0, 1, 2, 3 };

    public static PadBindings Defaults()
    {
        var b = new PadBindings();
        Set(b, 0, Key.X, Key.Z, Key.Shift, Key.Enter, Key.Up, Key.Down, Key.Left, Key.Right);
        Set(b, 1, Key.G, Key.F, Key.R, Key.T, Key.W, Key.S, Key.A, Key.D);
        return b;
    }

    private static void Set(PadBindings b, int pad, params Key[] keys)
    {
        for (int i = 0; i < 8; i++) b.Keys[pad, i] = keys[i];
    }

    /// <summary>Defaults, overridden by whatever the settings file has (unknown key names are ignored).</summary>
    public static PadBindings Load()
    {
        var config = new ConfigFile();
        config.Load(SettingsPath);
        return FromConfig(config);
    }

    internal static PadBindings FromConfig(ConfigFile config)
    {
        PadBindings b = Defaults();
        if (!config.HasSection(Section))
        {
            b.Save();                                                           // write the defaults once, so they can be edited
            return b;
        }
        for (int pad = 0; pad < Pads; pad++)
        {
            for (int i = 0; i < 8; i++)
            {
                string name = $"pad{pad}.{PadBits.All[i].Name}";
                if (!config.HasSectionKey(Section, name)) continue;
                string text = (string)config.GetValue(Section, name, "");
                Key key = text.Length == 0 ? Key.None : OS.FindKeycodeFromString(text);
                if (key != Key.None || text.Length == 0) b.Keys[pad, i] = key;
            }
            string joy = $"pad{pad}.joypad";
            if (config.HasSectionKey(Section, joy)) b.Joypad[pad] = Math.Clamp((int)config.GetValue(Section, joy, pad), -1, 7);
        }
        return b;
    }

    /// <summary>Writes the <c>input</c> section; the rest of the settings file stays as it is.</summary>
    public void Save()
    {
        var config = new ConfigFile();
        config.Load(SettingsPath);
        for (int pad = 0; pad < Pads; pad++)
        {
            for (int i = 0; i < 8; i++)
                config.SetValue(Section, $"pad{pad}.{PadBits.All[i].Name}", Keys[pad, i] == Key.None ? "" : OS.GetKeycodeString(Keys[pad, i]));
            config.SetValue(Section, $"pad{pad}.joypad", Joypad[pad]);
        }
        config.Save(SettingsPath);
    }
}
