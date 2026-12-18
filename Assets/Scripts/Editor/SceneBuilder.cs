using System.IO;
using BlockOut.Core;
using BlockOut.View;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem.UI;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BlockOut.Editor
{
    /// <summary>
    /// Puts the game into its two scenes as normal objects, so the Hierarchy shows them in Edit mode:
    /// Gameplay (Managers and the UI with its four canvases) and MainMenu (the menu on its own canvas).
    /// Both also carry the Audio prefab, which holds the sound effects and the music.
    /// </summary>
    public static class SceneBuilder
    {
        private const string ScenesFolder = "Assets/Scenes";
        private const string GameplayPath = ScenesFolder + "/Gameplay.unity";
        private const string MenuPath = ScenesFolder + "/MainMenu.unity";
        private const string AudioPrefabPath = "Assets/Prefabs/Audio.prefab";

        /// <summary>Rebuilds both scenes and puts them in the Build Settings, the menu first.</summary>
        [MenuItem("Tools/Block Out/Build All Scenes")]
        public static void BuildAll()
        {
            OpenGameplay();
            Build();
            BuildMenu();
            OpenGameplay();
            Debug.Log("Built both scenes. Build Settings: MainMenu, then Gameplay.");
        }

        /// <summary>
        /// Rebuilds the managers and the UI of the Gameplay scene from code, with the art in Assets/UI and a sample level
        /// on the board. Safe to run again after changing the art: it replaces the old objects.
        /// </summary>
        [MenuItem("Tools/Block Out/Build Game Scene")]
        public static void Build()
        {
            // The first time, what was dragged into the sound and music slots moves into the Audio prefab.
            string sfxSettings = SettingsOf(Object.FindFirstObjectByType<SfxManager>());
            string musicSettings = SettingsOf(Object.FindFirstObjectByType<MusicManager>());
            GameObject audioPrefab = EnsureAudioPrefab(sfxSettings, musicSettings);

            // Old objects: this layout, and the single BlockOutGame object an earlier version used.
            DestroyNamed("Managers");
            DestroyNamed("Audio");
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

            PrefabUtility.InstantiatePrefab(audioPrefab);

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

        /// <summary>Builds (or rebuilds) the MainMenu scene and lists it first in the Build Settings.</summary>
        [MenuItem("Tools/Block Out/Build Menu Scene")]
        public static void BuildMenu()
        {
            GameObject audioPrefab = EnsureAudioPrefab(null, null);

            Directory.CreateDirectory(ScenesFolder);
            Scene scene = File.Exists(MenuPath)
                ? EditorSceneManager.OpenScene(MenuPath, OpenSceneMode.Single)
                : EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            DestroyNamed("Directional Light");
            DestroyNamed("Audio");
            DestroyNamed("MenuManager");
            DestroyNamed("EventSystem");
            DestroyNamed("MenuCanvas");

            PrefabUtility.InstantiatePrefab(audioPrefab);

            var events = new GameObject("EventSystem", typeof(EventSystem));
            events.AddComponent<InputSystemUIInputModule>();

            var canvasObject = new GameObject("MenuCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1000f, 1300f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            var managerObject = new GameObject("MenuManager");
            var menu = managerObject.AddComponent<MenuManager>();
            var serialized = new SerializedObject(menu);
            serialized.FindProperty("_canvas").objectReferenceValue = canvasObject.transform;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            // A sample of the menu, so it shows in the Hierarchy. Play mode draws it again from the saved stars.
            menu.Show(MenuManager.CountLevels());

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, MenuPath);
            SetBuildScenes();
            Debug.Log("Built the MainMenu scene and saved it.");
        }

        // The menu is the first scene, the game the second.
        private static void SetBuildScenes()
        {
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(MenuPath, true),
                new EditorBuildSettingsScene(GameplayPath, true)
            };
        }

        private static void OpenGameplay()
        {
            if (SceneManager.GetActiveScene().path != GameplayPath)
                EditorSceneManager.OpenScene(GameplayPath, OpenSceneMode.Single);
        }

        // The Audio prefab: the sound effects and the music in one place, used by both scenes. Made once, from the
        // settings the old scene had. After that, edit the prefab to change a sound.
        private static GameObject EnsureAudioPrefab(string sfxSettings, string musicSettings)
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(AudioPrefabPath);
            if (existing != null) return existing;

            Directory.CreateDirectory("Assets/Prefabs");
            var root = new GameObject("Audio");
            root.AddComponent<AudioRoot>();

            var sfxObject = new GameObject("SfxManager");
            sfxObject.transform.SetParent(root.transform, false);
            Restore(sfxObject.AddComponent<SfxManager>(), sfxSettings);

            var musicObject = new GameObject("MusicManager");
            musicObject.transform.SetParent(root.transform, false);
            Restore(musicObject.AddComponent<MusicManager>(), musicSettings);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, AudioPrefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        // All the saved settings of a component as text (audio files and mixer groups included), or null if there is none.
        private static string SettingsOf(Component component)
        {
            return component != null ? EditorJsonUtility.ToJson(component) : null;
        }

        private static void Restore(Component component, string settings)
        {
            if (settings != null) EditorJsonUtility.FromJsonOverwrite(settings, component);
            EditorUtility.SetDirty(component);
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
