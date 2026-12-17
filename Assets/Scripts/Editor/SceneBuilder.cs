using BlockOut.Core;
using BlockOut.View;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BlockOut.Editor
{
    /// <summary>
    /// Puts the game into the open scene as normal objects, so the Hierarchy shows them in Edit mode:
    /// a Managers object holding the GameManager, UiManager and SfxManager, and the UI with its four canvases.
    /// </summary>
    public static class SceneBuilder
    {
        /// <summary>
        /// Rebuilds the managers and the UI from code, with the art in Assets/UI and a sample level on the board.
        /// Safe to run again after changing the art: it replaces the old objects.
        /// </summary>
        [MenuItem("Tools/Block Out/Build Game Scene")]
        public static void Build()
        {
            // Old objects: this layout, and the single BlockOutGame object an earlier version used.
            DestroyNamed("Managers");
            DestroyNamed("BlockOutGame");
            DestroyNamed("UI");

            var root = new GameObject("Managers");
            Undo.RegisterCreatedObjectUndo(root, "Build Block Out game");

            var uiObject = new GameObject("UiManager");
            uiObject.transform.SetParent(root.transform, false);
            var ui = uiObject.AddComponent<UiManager>();

            var gameObject = new GameObject("GameManager");
            gameObject.transform.SetParent(root.transform, false);
            var game = gameObject.AddComponent<GameManager>();

            var sfxObject = new GameObject("SfxManager");
            sfxObject.transform.SetParent(root.transform, false);
            sfxObject.AddComponent<SfxManager>();

            // The GameManager keeps a saved reference to the UiManager.
            var serialized = new SerializedObject(game);
            serialized.FindProperty("_ui").objectReferenceValue = ui;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            ui.BuildScreen();
            ui.BuildPreview(LoadLevels());

            EditorUtility.SetDirty(game);
            EditorUtility.SetDirty(ui);
            EditorSceneManager.MarkSceneDirty(root.scene);
            EditorSceneManager.SaveScene(root.scene);
            Selection.activeObject = root;
            Debug.Log("Built Managers and UI in " + root.scene.name + " and saved the scene.");
        }

        // The levels, for the sample board shown in the editor.
        private static LevelData[] LoadLevels()
        {
            var asset = Resources.Load<TextAsset>("levels");
            LevelsFile file = asset != null ? JsonUtility.FromJson<LevelsFile>(asset.text) : null;
            return file != null ? file.levels : null;
        }

        private static void DestroyNamed(string name)
        {
            GameObject found;
            while ((found = GameObject.Find(name)) != null)
                Undo.DestroyObjectImmediate(found);
        }
    }
}
