using System.Diagnostics;
using System.Text;
using BlockOut.Core;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace BlockOut.Editor
{
    /// <summary>Editor tools for the level data.</summary>
    public static class LevelTools
    {
        [MenuItem("Tools/Block Out/Verify Levels")]
        public static void Verify()
        {
            TextAsset asset = Resources.Load<TextAsset>("levels");
            if (asset == null)
            {
                Debug.LogError("Resources/levels.json not found.");
                return;
            }

            LevelsFile file = JsonUtility.FromJson<LevelsFile>(asset.text);
            foreach (LevelData level in file.levels)
            {
                var watch = Stopwatch.StartNew();
                SolveResult result;
                try
                {
                    result = Solver.Solve(level);
                }
                catch (System.ArgumentException error)
                {
                    Debug.LogError("Level " + level.id + " has bad data: " + error.Message);
                    continue;
                }

                if (result.HitLimit)
                {
                    Debug.LogWarning("Level " + level.id + ": stopped after " + result.StatesVisited + " states, result unknown.");
                }
                else if (!result.Solved)
                {
                    Debug.LogError("Level " + level.id + ": NOT SOLVABLE (" + result.StatesVisited + " states searched).");
                }
                else
                {
                    var text = new StringBuilder();
                    text.Append("Level ").Append(level.id).Append(": solvable, min moves ").Append(result.MinMoves)
                        .Append(", time ").Append(level.time).Append("s (")
                        .Append(result.MinMoves > 0 ? (level.time / (float)result.MinMoves).ToString("0.0") : "-")
                        .Append(" s per move), ").Append(result.StatesVisited).Append(" states, ")
                        .Append(watch.ElapsedMilliseconds).Append(" ms");
                    foreach (string step in result.Steps)
                        text.Append("\n  ").Append(step);
                    Debug.Log(text.ToString());
                }
            }
        }
    }
}
