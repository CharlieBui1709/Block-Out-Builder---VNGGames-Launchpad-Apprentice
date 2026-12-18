using BlockOut.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

namespace BlockOut.View
{
    /// <summary>
    /// Runs the main menu scene: shows the menu with the saved stars and opens the game scene on the level chosen.
    /// The drawing itself is in <see cref="MainMenu"/>.
    /// </summary>
    public sealed class MenuManager : MonoBehaviour
    {
        // The canvas the menu is drawn on. Built in the editor (Tools > Block Out > Build Menu Scene).
        [SerializeField] private RectTransform _canvas;

        private int _levelCount;

        private void Start()
        {
            var module = FindAnyObjectByType<InputSystemUIInputModule>();
            if (module != null && module.actionsAsset == null) module.AssignDefaultActions(); // a saved scene cannot keep these

            _ = SfxManager.Instance; // loads the sounds now, so the first click is not late

            _levelCount = CountLevels();
            Show(_levelCount);
        }

        /// <summary>Draws the menu again from the saved stars. Also used in the editor, for the sample in the Hierarchy.</summary>
        public void Show(int levelCount)
        {
            if (_canvas == null || levelCount <= 0) return;

            for (int i = _canvas.childCount - 1; i >= 0; i--)
            {
                GameObject old = _canvas.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(old);
                else DestroyImmediate(old);
            }

            var stars = new int[levelCount];
            var unlocked = new bool[levelCount];
            int next = -1; // the first open level with no stars yet
            for (int i = 0; i < levelCount; i++)
            {
                stars[i] = Progress.Stars(i);
                unlocked[i] = Progress.Unlocked(i);
                if (next < 0 && unlocked[i] && stars[i] == 0) next = i;
            }

            MainMenu.Build(_canvas, stars, unlocked, next, Play);
        }

        private static void Play(int level)
        {
            Progress.StartLevel = level;
            SceneManager.LoadScene(Progress.GameScene);
        }

        /// <summary>How many levels levels.json holds.</summary>
        public static int CountLevels()
        {
            TextAsset asset = Resources.Load<TextAsset>("levels");
            LevelsFile file = asset != null ? JsonUtility.FromJson<LevelsFile>(asset.text) : null;
            return file != null && file.levels != null ? file.levels.Length : 0;
        }
    }
}
