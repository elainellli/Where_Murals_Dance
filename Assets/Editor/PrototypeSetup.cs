using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace WallDance.Editor
{
    public static class PrototypeSetup
    {
        [MenuItem("Wall Dance/Configure Ribbon")]
        public static void ConfigureRibbon()
        {
            const string path = "Assets/丝带.png";
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new System.InvalidOperationException("Ribbon PNG is missing.");
            importer.textureType = TextureImporterType.Default;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = 4096;
            importer.isReadable = true;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            EditorSceneManager.OpenScene("Assets/Scenes/Prototype.unity");
            var prototype = Object.FindFirstObjectByType<RibbonPrototype>();
            var ribbon = prototype.GetComponent<ProceduralRibbon>();
            if (ribbon == null) ribbon = prototype.gameObject.AddComponent<ProceduralRibbon>();
            var serialized = new SerializedObject(ribbon);
            serialized.FindProperty("ribbonTexture").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.SaveScene(prototype.gameObject.scene);
        }

        [MenuItem("Wall Dance/Configure Artwork")]
        public static void ConfigureArtwork()
        {
            const string path = "Assets/dunhuang-four-scene-panorama.png";
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new System.InvalidOperationException("Panorama texture is missing.");
            importer.textureType = TextureImporterType.Default;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = 16384;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
            EditorSceneManager.OpenScene("Assets/Scenes/Prototype.unity");
            var prototype = Object.FindFirstObjectByType<RibbonPrototype>();
            var serialized = new SerializedObject(prototype);
            serialized.FindProperty("backgroundTexture").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.SaveScene(prototype.gameObject.scene);
        }

        [MenuItem("Wall Dance/Open Prototype")]
        public static void OpenPrototype()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene("Assets/Scenes/Prototype.unity");
        }

        [MenuItem("Wall Dance/Build macOS MVP")]
        public static void BuildMac()
        {
            PlayerSettings.companyName = "WallDance";
            PlayerSettings.productName = "壁上乐舞 MVP";
            PlayerSettings.defaultScreenWidth = 2560;
            PlayerSettings.defaultScreenHeight = 1440;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            var options = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/Prototype.unity" },
                locationPathName = "Builds/WallDance.app",
                target = BuildTarget.StandaloneOSX,
                options = BuildOptions.Development
            };
            var report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
                throw new System.InvalidOperationException("Build failed: " + report.summary.result);
        }
    }
}
