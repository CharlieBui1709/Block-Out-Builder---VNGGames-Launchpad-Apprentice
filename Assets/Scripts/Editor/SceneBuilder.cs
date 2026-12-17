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
        /// <summary>
        /// Rebuilds BlockOutGame (logic) and UI (four canvases) from code, with the art in Resources/Skin and a
        /// sample level on the board. Safe to run again after changing the art: it replaces the old objects.
        /// </summary>
        [MenuItem("Tools/Block Out/Build Game Scene")]
        public static void Build()
        {
            foreach (GameController old in Object.FindObjectsByType<GameController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                Undo.DestroyObjectImmediate(old.gameObject);

            GameObject oldUi = GameObject.Find("UI");
            if (oldUi != null && oldUi.GetComponentInChildren<Canvas>(true) != null)
                Undo.DestroyObjectImmediate(oldUi);

            var root = new GameObject("BlockOutGame");
            Undo.RegisterCreatedObjectUndo(root, "Build Block Out game");

            var controller = root.AddComponent<GameController>();
            controller.BuildScreen();
            controller.BuildPreview();

            EditorUtility.SetDirty(controller);
            EditorSceneManager.MarkSceneDirty(root.scene);
            EditorSceneManager.SaveScene(root.scene);
            Selection.activeObject = root;
            Debug.Log("Built BlockOutGame and UI in " + root.scene.name + " and saved the scene.");
        }
    }
}
