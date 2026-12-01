using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace WallDance.Editor
{
    /// <summary>
    /// Installs the repository's piano-v7 preview as the prototype background music.
    /// Requires a completed git lfs pull: the committed MP3 is an LFS pointer until then.
    /// </summary>
    public static class MusicInstaller
    {
        private const string Source = "Music/piano-v7/full-preview.mp3";
        private const string Target = "Assets/Audio/PianoV7Full.mp3";

        [MenuItem("Wall Dance/Install Piano v7 Music")]
        public static void Install()
        {
            var info = new FileInfo(Source);
            if (!info.Exists || info.Length < 1000)
            {
                Debug.LogError("Wall Dance: Music/piano-v7/full-preview.mp3 is an LFS pointer or missing. Run git lfs pull first.");
                return;
            }

            Directory.CreateDirectory("Assets/Audio");
            File.Copy(Source, Target, true);
            AssetDatabase.ImportAsset(Target, ImportAssetOptions.ForceUpdate);

            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(Target);
            if (clip == null)
            {
                Debug.LogError("Wall Dance: failed to import " + Target);
                return;
            }

            EditorSceneManager.OpenScene("Assets/Scenes/Prototype.unity");
            var prototype = Object.FindFirstObjectByType<RibbonPrototype>();
            if (prototype == null)
            {
                Debug.LogError("Wall Dance: RibbonPrototype not found in Prototype scene.");
                return;
            }

            var serialized = new SerializedObject(prototype);
            serialized.FindProperty("backgroundMusic").objectReferenceValue = clip;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.SaveScene(prototype.gameObject.scene);

            Debug.Log("Wall Dance: piano-v7 music installed and assigned to RibbonPrototype.");
        }
    }
}
