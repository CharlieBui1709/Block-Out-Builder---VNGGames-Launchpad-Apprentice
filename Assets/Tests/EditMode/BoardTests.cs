using BlockOut.Core;
using NUnit.Framework;
using UnityEngine;

namespace BlockOut.Tests
{
    public class BoardTests
    {
        // Level 1 as designed: three 1x1 blocks, three doors, three moves to win.
        private static LevelData Level1()
        {
            return new LevelData
            {
                id = 1,
                w = 5,
                h = 5,
                time = 120,
                blocks = new[]
                {
                    new BlockData { id = "red1", color = "red", x = 2, y = 2 },
                    new BlockData { id = "blue1", color = "blue", x = 1, y = 2 },
                    new BlockData { id = "green1", color = "green", x = 3, y = 4 }
                },
                doors = new[]
                {
                    new DoorData { side = "top", from = 2, to = 2, color = "red" },
                    new DoorData { side = "right", from = 2, to = 2, color = "blue" },
                    new DoorData { side = "bottom", from = 3, to = 3, color = "green" }
                },
                walls = new WallData[0]
            };
        }

        private static LevelData SingleBlock(string color, string doorColor, WallData[] walls = null)
        {
            return new LevelData
            {
                id = 0,
                w = 5,
                h = 5,
                time = 60,
                blocks = new[] { new BlockData { id = "b", color = color, x = 2, y = 2 } },
                doors = new[] { new DoorData { side = "top", from = 2, to = 2, color = doorColor } },
                walls = walls ?? new WallData[0]
            };
        }

        [Test]
        public void Level1_ThreeMoves_Wins()
        {
            var board = new Board(Level1());
            Assert.IsFalse(board.IsWon);

            Assert.AreEqual(MoveKind.Exited, board.Drag("red1", new GridPos(2, -1)).Kind);
            Assert.AreEqual(MoveKind.Exited, board.Drag("blue1", new GridPos(5, 2)).Kind);
            Assert.AreEqual(MoveKind.Exited, board.Drag("green1", new GridPos(3, 5)).Kind);

            Assert.IsTrue(board.IsWon);
            Assert.AreEqual(3, board.MovesCount);
        }

        [Test]
        public void Level1_BlueFirst_IsBlockedByRed()
        {
            var board = new Board(Level1());

            MoveResult result = board.Drag("blue1", new GridPos(5, 2));

            Assert.AreEqual(MoveKind.Blocked, result.Kind);
            Assert.AreEqual(new GridPos(1, 2), board.GetBlock("blue1").Position);
            Assert.AreEqual(0, board.MovesCount);
            Assert.IsFalse(result.CountsAsMove);
        }

        [Test]
        public void DiagonalDrag_IsInvalid()
        {
            var board = new Board(Level1());

            MoveResult result = board.Drag("red1", new GridPos(3, 1));

            Assert.AreEqual(MoveKind.Invalid, result.Kind);
            Assert.AreEqual(new GridPos(2, 2), board.GetBlock("red1").Position);
            Assert.AreEqual(0, board.MovesCount);
        }

        [Test]
        public void ReleaseOnOwnCell_IsNoChange()
        {
            var board = new Board(Level1());

            MoveResult result = board.Drag("red1", new GridPos(2, 2));

            Assert.AreEqual(MoveKind.NoChange, result.Kind);
            Assert.AreEqual(0, board.MovesCount);
        }

        [Test]
        public void DropOnFreeCell_Moves()
        {
            var board = new Board(Level1());

            MoveResult result = board.Drag("red1", new GridPos(2, 0));

            Assert.AreEqual(MoveKind.Moved, result.Kind);
            Assert.AreEqual(new GridPos(2, 0), board.GetBlock("red1").Position);
            Assert.AreEqual(1, board.MovesCount);
        }

        [Test]
        public void WrongColourDoor_StopsBlockInFrontOfIt()
        {
            // Red block, blue door on the top edge.
            var board = new Board(SingleBlock("red", "blue"));

            MoveResult result = board.Drag("b", new GridPos(2, -1));

            Assert.AreEqual(MoveKind.Moved, result.Kind);
            Assert.AreEqual(new GridPos(2, 0), board.GetBlock("b").Position);
            Assert.AreEqual(0, board.ExitedCount);
            Assert.IsFalse(board.IsWon);
        }

        [Test]
        public void Wall_BlocksPath()
        {
            var walls = new[] { new WallData { x = 2, y = 1 } };
            var board = new Board(SingleBlock("red", "red", walls));

            MoveResult result = board.Drag("b", new GridPos(2, -1));

            Assert.AreEqual(MoveKind.Blocked, result.Kind);
            Assert.AreEqual(new GridPos(2, 2), board.GetBlock("b").Position);
        }

        [Test]
        public void ExitedBlock_CannotBeDraggedAgain()
        {
            var board = new Board(SingleBlock("red", "red"));
            Assert.AreEqual(MoveKind.Exited, board.Drag("b", new GridPos(2, -1)).Kind);

            MoveResult again = board.Drag("b", new GridPos(2, 0));

            Assert.AreEqual(MoveKind.Invalid, again.Kind);
            Assert.AreEqual(1, board.MovesCount);
        }

        // The same file the game loads at runtime.
        private static LevelsFile LoadLevels()
        {
            TextAsset asset = Resources.Load<TextAsset>("levels");
            Assert.IsNotNull(asset, "Resources/levels.json not found");
            return JsonUtility.FromJson<LevelsFile>(asset.text);
        }

        [Test]
        public void LevelsJson_ParsesLevel1()
        {
            LevelsFile file = LoadLevels();

            Assert.AreEqual(1, file.levels[0].id);
            Assert.AreEqual(3, file.levels[0].blocks.Length);
            Assert.AreEqual(3, file.levels[0].doors.Length);
        }

        [Test]
        public void LevelsJson_EveryLevelBuildsABoard()
        {
            foreach (LevelData level in LoadLevels().levels)
            {
                Assert.DoesNotThrow(() => new Board(level), "level " + level.id);
                Assert.Greater(level.time, 0, "level " + level.id + " needs a time limit");
            }
        }

        [Test]
        public void Level2_FiveMoves_Wins()
        {
            var board = new Board(LoadLevels().levels[1]);

            Assert.AreEqual(MoveKind.Exited, board.Drag("blue1", new GridPos(5, 1)).Kind);
            Assert.AreEqual(MoveKind.Exited, board.Drag("blue2", new GridPos(5, 1)).Kind);
            Assert.AreEqual(MoveKind.Exited, board.Drag("green1", new GridPos(4, 5)).Kind);
            Assert.AreEqual(MoveKind.Moved, board.Drag("red1", new GridPos(1, 3)).Kind);
            Assert.AreEqual(MoveKind.Exited, board.Drag("red1", new GridPos(-1, 3)).Kind);

            Assert.IsTrue(board.IsWon);
            Assert.AreEqual(5, board.MovesCount);
        }

        [Test]
        public void Level2_DragUpIntoWall_CostsNoMove()
        {
            var board = new Board(LoadLevels().levels[1]);

            MoveResult result = board.Drag("red1", new GridPos(1, -1));

            Assert.AreEqual(MoveKind.Blocked, result.Kind);
            Assert.AreEqual(0, board.MovesCount);
        }

        [Test]
        public void Preview_DoesNotChangeTheBoard()
        {
            var board = new Board(Level1());

            MoveResult preview = board.Preview("red1", new GridPos(2, -1));

            Assert.AreEqual(MoveKind.Exited, preview.Kind);
            Assert.AreEqual(new GridPos(2, 2), board.GetBlock("red1").Position);
            Assert.IsFalse(board.GetBlock("red1").Exited);
            Assert.AreEqual(0, board.MovesCount);
        }

        // The solver uses CollectMoves while the game uses Preview. They must never disagree.
        [Test]
        public void CollectMoves_MatchesPreviewForEveryLevelAtStart()
        {
            foreach (LevelData level in LoadLevels().levels)
            {
                var board = new Board(level);
                foreach (Block block in board.Blocks)
                {
                    var moves = new System.Collections.Generic.List<MoveResult>();
                    board.CollectMoves(block, moves);

                    foreach (MoveResult move in moves)
                    {
                        MoveResult preview = board.Preview(block.Id, move.To);
                        Assert.AreEqual(move.Kind, preview.Kind, "level " + level.id + " " + block.Id + " to " + move.To);
                        Assert.AreEqual(move.To, preview.To, "level " + level.id + " " + block.Id + " to " + move.To);
                    }
                }
            }
        }
    }
}
