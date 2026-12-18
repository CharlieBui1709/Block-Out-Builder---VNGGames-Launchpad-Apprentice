using System.Collections.Generic;
using UnityEngine;

namespace BlockOut.View
{
    /// <summary>
    /// What the two scenes share: their names, the level the game scene should open on, and the stars earned.
    /// The stars live only for this run of the game: stopping and starting again (Play mode or the browser tab) begins
    /// from nothing, so every new session starts with only level 1 open.
    /// </summary>
    public static class Progress
    {
        public const string MenuScene = "MainMenu";
        public const string GameScene = "Gameplay";

        private static readonly Dictionary<int, int> StarsByLevel = new Dictionary<int, int>();

        /// <summary>The level the game scene opens on. The menu sets it before loading the game.</summary>
        public static int StartLevel;

        // Clears everything when the game starts, also in the editor when Enter Play Mode keeps the old static values.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            StarsByLevel.Clear();
            StartLevel = 0;
        }

        /// <summary>The best result on a level in this run, 0 (not won yet) to 3.</summary>
        public static int Stars(int level)
        {
            return StarsByLevel.TryGetValue(level, out int stars) ? stars : 0;
        }

        /// <summary>Keeps the result if it beats the one kept so far.</summary>
        public static void Record(int level, int stars)
        {
            if (stars > Stars(level)) StarsByLevel[level] = stars;
        }

        /// <summary>The first level is always open; each next one opens when the one before it has a star.</summary>
        public static bool Unlocked(int level)
        {
            return level == 0 || Stars(level - 1) > 0;
        }
    }
}
