using BlockOut.View;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BlockOut.Editor
{
    /// <summary>
    /// Puts the game into the open scene as normal objects, so the Hierarchy shows them in Edit mode.
    /// </summary>
    public static class SceneBuilder
    {
        [MenuItem("Tools/Block Out/Build Game Scene")]
        public static void Build()
        {
            var existing = Object.FindAnyObjectByType<GameController>();
            if (existing != null)
            {
                Selection.activeObject = existing.gameObject;
                Debug.Log("The scene already has a BlockOutGame object.");
                return;
            }

            var root = new GameObject("BlockOutGame");
            Undo.RegisterCreatedObjectUndo(root, "Build Block Out game");

            var controller = root.AddComponent<GameController>();
            controller.BuildScreen();

            EditorUtility.SetDirty(controller);
            EditorSceneManager.MarkSceneDirty(root.scene);
            EditorSceneManager.SaveScene(root.scene);
            Selection.activeObject = root;
            Debug.Log("Built the game objects in " + root.scene.name + " and saved the scene.");
        }
    }
}
