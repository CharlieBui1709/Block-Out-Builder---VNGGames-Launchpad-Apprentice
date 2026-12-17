using BlockOut.Core;
using NUnit.Framework;
using UnityEngine;

namespace BlockOut.Tests
{
    public class SolverTests
    {
        private static LevelData Level(int id)
        {
            TextAsset asset = Resources.Load<TextAsset>("levels");
            Assert.IsNotNull(asset, "Resources/levels.json not found");
            foreach (LevelData level in JsonUtility.FromJson<LevelsFile>(asset.text).levels)
                if (level.id == id) return level;

            Assert.Fail("level " + id + " not found");
            return null;
        }

        // The par of each level is the true minimum, so it is pinned here. If a level layout changes,
        // this is where the new par is confirmed.
        [TestCase(1, 3)]
        [TestCase(2, 5)]
        [TestCase(3, 7)]
        [TestCase(4, 13)]
        [TestCase(5, 18)]
        public void Level_HasExpectedParAndIsSolvable(int id, int par)
        {
            // A generous time limit: level 5 is the biggest search and a slow machine needs more room.
            LevelData level = Level(id);
            SolveResult result = Solver.Solve(level, maxSeconds: 90);

            Assert.AreEqual(par, level.par, "the par written in levels.json for level " + id);
            Assert.IsTrue(result.Solved, "level " + id + " should be solvable");
            Assert.IsFalse(result.HitLimit);
            Assert.AreEqual(par, result.MinMoves, "par of level " + id);
            Assert.AreEqual(par, result.Steps.Count);
        }

        [Test]
        public void BlockWithNoDoorOfItsColour_IsUnsolvable()
        {
            var level = new LevelData
            {
                id = 99,
                w = 3,
                h = 3,
                time = 30,
                blocks = new[] { new BlockData { id = "a", color = "red", x = 1, y = 1 } },
                doors = new[] { new DoorData { side = "top", from = 1, to = 1, color = "blue" } },
                walls = new WallData[0]
            };

            SolveResult result = Solver.Solve(level);

            Assert.IsFalse(result.Solved);
            Assert.IsFalse(result.HitLimit);
        }

        [Test]
        public void WallThatSealsTheOnlyRoute_IsUnsolvable()
        {
            var level = new LevelData
            {
                id = 98,
                w = 3,
                h = 3,
                time = 30,
                blocks = new[] { new BlockData { id = "a", color = "red", x = 1, y = 1 } },
                doors = new[] { new DoorData { side = "top", from = 1, to = 1, color = "red" } },
                walls = new[] { new WallData { x = 1, y = 0 } }
            };

            SolveResult result = Solver.Solve(level);

            Assert.IsFalse(result.Solved);
        }
    }
}
