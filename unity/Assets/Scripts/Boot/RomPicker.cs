using System;
using System.IO;
using Kunio.Game.Content;
using UnityEngine;

namespace Kunio.Client.Boot
{
    /// <summary>
    /// First screen: the player points the game at their own ROM file. The file is validated with
    /// <see cref="ClassicRomImage"/> (iNES layout, mapper 4, sizes, SHA-256 of the supported release)
    /// and kept in memory (<see cref="KunioSession"/>); only the path is remembered between runs.
    /// </summary>
    public sealed class RomPicker : MonoBehaviour
    {
        private const string PathKey = "kunio.romPath";

        private string _path = "";
        private string _message = "";
        private bool _ok;

        private void Awake()
        {
            _path = PlayerPrefs.GetString(PathKey, "");
            if (_path.Length != 0 && File.Exists(_path)) Load();
        }

        private void OnGUI()
        {
            float scale = Mathf.Max(1f, Screen.height / 540f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float width = Screen.width / scale;

            GUILayout.BeginArea(new Rect(24, 24, width - 48, 400));
            GUILayout.Label("Kunio-kun no Nekketsu Soccer League — ROM");
            GUILayout.Label("The game needs your own copy of the Japanese NES ROM. It is read from where it is and never copied.");
            GUILayout.BeginHorizontal();
            _path = GUILayout.TextField(_path, GUILayout.ExpandWidth(true));
            if (NativeFileDialog.IsSupported && GUILayout.Button("Browse…", GUILayout.Width(100)))
            {
                string chosen = NativeFileDialog.OpenNesFile(Directory.Exists(Path.GetDirectoryName(_path) ?? "") ? Path.GetDirectoryName(_path) : null);
                if (!string.IsNullOrEmpty(chosen)) { _path = chosen; Load(); }
            }
            if (GUILayout.Button("Load", GUILayout.Width(80))) Load();
            GUILayout.EndHorizontal();

            Color previous = GUI.color;
            GUI.color = _ok ? Color.green : new Color(1f, 0.5f, 0.4f);
            if (_message.Length != 0) GUILayout.Label(_message);
            GUI.color = previous;
            GUILayout.EndArea();
        }

        private void Load()
        {
            _ok = false;
            KunioSession.Rom = null;
            try
            {
                ClassicRomImage rom = ClassicRomImage.Load(_path);
                KunioSession.Rom = rom;
                KunioSession.RomPath = _path;
                PlayerPrefs.SetString(PathKey, _path);
                PlayerPrefs.Save();
                _ok = true;
                _message = $"ROM OK (SHA-256 {rom.Sha256.Substring(0, 16)}…).";
            }
            catch (ClassicRomException e)
            {
                _message = $"Unsupported ROM ({e.Error}): {e.Message}";
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is NotSupportedException)
            {
                _message = $"Cannot read the file: {e.Message}";
            }
        }
    }
}
