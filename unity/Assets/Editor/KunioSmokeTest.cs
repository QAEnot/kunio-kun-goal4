using System;
using Kunio.Game.Content;
using Kunio.Game.Presentation.Ppu;
using UnityEditor;
using UnityEngine;

namespace Kunio.Client.Editor
{
    /// <summary>
    /// Batch-mode check that the plugin assemblies run inside Unity's runtime:
    /// Unity.exe -batchmode -projectPath unity -executeMethod Kunio.Client.Editor.KunioSmokeTest.Run -kunioRom &lt;path&gt; -quit
    /// Exits with 0 when the ROM validates and a frame renders, 1 otherwise.
    /// </summary>
    public static class KunioSmokeTest
    {
        public static void Run()
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-kunioRom");
            string path = i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
            try
            {
                if (path == null) throw new ArgumentException("Pass -kunioRom <path>.");
                ClassicRomImage rom = ClassicRomImage.Load(path);
                var chr = new byte[0x20000];
                for (int b = 0; b < 128; b++)
                    for (int o = 0; o < 0x400; o++) chr[(b << 10) | o] = rom.Prg.ReadChr(b, o);
                var state = new PpuState(chr) { Mask = 0x18 };
                var frame = new PpuFrame();
                new ScanlineRenderer(state).RenderFrame(frame, null);
                Debug.Log($"KUNIO SMOKE OK: ROM {rom.Sha256}, frame {frame.Pixels.Length} pixels.");
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogError("KUNIO SMOKE FAILED: " + e);
                EditorApplication.Exit(1);
            }
        }
    }
}
