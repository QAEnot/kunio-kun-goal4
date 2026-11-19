using Kunio.Client.Boot;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Kunio.Client.Editor
{
    /// <summary>
    /// Builds the scenes from code so they can be regenerated in batch mode
    /// (Unity.exe -batchmode -executeMethod Kunio.Client.Editor.KunioSceneBuilder.BuildAll -quit).
    /// </summary>
    public static class KunioSceneBuilder
    {
        public const string BootScene = "Assets/Scenes/Boot.unity";

        [MenuItem("Kunio/Rebuild scenes")]
        public static void BuildAll()
        {
            System.IO.Directory.CreateDirectory("Assets/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camera = new GameObject("Main Camera", typeof(Camera)).GetComponent<Camera>();
            camera.tag = "MainCamera";
            camera.orthographic = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;

            new GameObject("Boot", typeof(RomPicker));

            EditorSceneManager.SaveScene(scene, BootScene);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(BootScene, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("Kunio scenes rebuilt.");
        }
    }
}
