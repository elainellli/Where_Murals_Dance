using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace WallDance.Editor
{
    /// <summary>
    /// One-click setup for the optional wall view transition.
    /// Menu: Wall Dance -> Install View Transition
    /// Adds WallViewSwitcher to the existing Wall Dance Prototype object and saves the scene,
    /// so no manual component dragging is required on the teammate side.
    /// The component is enabled by default; uncheck "Enable View Transition" in the Inspector
    /// to compare against the original camera behaviour.
    /// </summary>
    public static class ViewTransitionInstaller
    {
        [MenuItem("Wall Dance/Install View Transition")]
        public static void Install()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Prototype.unity");
            var prototype = Object.FindFirstObjectByType<RibbonPrototype>();
            if (prototype == null)
            {
                Debug.LogError("Wall Dance: RibbonPrototype not found in Prototype scene.");
                return;
            }

            var switcher = prototype.GetComponent<WallViewSwitcher>();
            if (switcher == null)
            {
                switcher = prototype.gameObject.AddComponent<WallViewSwitcher>();
            }

            EditorUtility.SetDirty(switcher);
            EditorSceneManager.SaveScene(prototype.gameObject.scene);
            Debug.Log("Wall Dance: view transition installed. Adjust it under Wall Dance Prototype > Wall View Switcher.");
        }
    }
}
