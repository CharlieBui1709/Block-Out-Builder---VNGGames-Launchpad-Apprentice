using System.Collections.Generic;
using BlockOut.Core;
using NUnit.Framework;

namespace BlockOut.Tests
{
    /// <summary>Blocks with more than one cell: bars, bigger rectangles and other shapes.</summary>
    public class ShapeTests
    {
        private static BlockData Dot(string id, string color, int x, int y)
        {
            return new BlockData { id = id, color = color, x = x, y = y };
        }

        private static BlockData Rect(string id, string color, int x, int y, int w, int h)
        {
            return new BlockData { id = id, color = color, x = x, y = y, w = w, h = h };
        }

        // The red L:  X.
        //             XX
        private static BlockData RedL(int x, int y)
        {
            return new BlockData
            {
                id = "L",
                color = "red",
                x = x,
                y = y,
                cells = new[]
                {
                    new CellData { x = 0, y = 0 },
                    new CellData { x = 0, y = 1 },
                    new CellData { x = 1, y = 1 }
                }
            };
        }

        private static DoorData Door(string side, int from, int to, string color)
        {
            return new DoorData { side = side, from = from, to = to, color = color };
        }

        private static LevelData Level(int w, int h, BlockData[] blocks, DoorData[] doors, params WallData[] walls)
        {
            return new LevelData { id = 0, w = w, h = h, time = 60, blocks = blocks, doors = doors, walls = walls };
        }

        private static WallData Wall(int x, int y)
        {
            return new WallData { x = x, y = y };
        }

        [Test]
        public void WideBar_CannotLeaveThroughANarrowDoor()
        {
            var board = new Board(Level(5, 5,
                new[] { Rect("bar", "red", 1, 2, 2, 1) },
                new[] { Door("top", 1, 1, "red") }));

            MoveResult result = board.Drag("bar", new GridPos(1, -1));

            // It slides up to the edge and stops in front of the door.
            Assert.AreEqual(MoveKind.Moved, result.Kind);
            Assert.AreEqual(new GridPos(1, 0), result.To);
            Assert.AreEqual(0, board.ExitedCount);
        }

        [Test]
        public void WideBar_LeavesThroughAWideDoor()
        {
            var board = new Board(Level(5, 5,
                new[] { Rect("bar", "red", 1, 2, 2, 1) },
                new[] { Door("top", 1, 2, "red") }));

            MoveResult result = board.Drag("bar", new GridPos(1, -1));

            Assert.AreEqual(MoveKind.Exited, result.Kind);
            Assert.IsTrue(board.IsWon);
        }

        [Test]
        public void WideBar_NeedsTheDoorToCoverItsWholeWidth_NotJustOneColumn()
        {
            // The door covers columns 2 and 3, the bar sits on columns 1 and 2.
            var board = new Board(Level(5, 5,
                new[] { Rect("bar", "red", 1, 2, 2, 1) },
                new[] { Door("top", 2, 3, "red") }));

            Assert.AreEqual(MoveKind.Moved, board.Drag("bar", new GridPos(1, -1)).Kind);
            Assert.AreEqual(0, board.ExitedCount);
        }

        [Test]
        public void TallBar_NeedsATallDoorOnTheSide()
        {
            var narrow = new Board(Level(6, 6,
                new[] { Rect("bar", "blue", 4, 2, 1, 2) },
                new[] { Door("right", 2, 2, "blue") }));
            Assert.AreEqual(MoveKind.Moved, narrow.Drag("bar", new GridPos(6, 2)).Kind);
            Assert.AreEqual(new GridPos(5, 2), narrow.GetBlock("bar").Position);

            var wide = new Board(Level(6, 6,
                new[] { Rect("bar", "blue", 4, 2, 1, 2) },
                new[] { Door("right", 2, 3, "blue") }));
            Assert.AreEqual(MoveKind.Exited, wide.Drag("bar", new GridPos(6, 2)).Kind);
        }

        [Test]
        public void LShape_CannotSqueezeThroughADoorNarrowerThanItsBoundingBox()
        {
            // Only the top cell of the L would reach the door row, but the L is two cells wide.
            var narrow = new Board(Level(6, 6,
                new[] { RedL(1, 3) },
                new[] { Door("top", 1, 1, "red") }));

            MoveResult stopped = narrow.Drag("L", new GridPos(1, -1));

            Assert.AreEqual(MoveKind.Moved, stopped.Kind);
            Assert.AreEqual(new GridPos(1, 0), stopped.To); // it waits in front of the door
            Assert.AreEqual(0, narrow.ExitedCount);
        }

        [Test]
        public void LShape_LeavesThroughADoorAsWideAsItsBoundingBox()
        {
            var board = new Board(Level(6, 6,
                new[] { RedL(1, 3) },
                new[] { Door("top", 1, 2, "red") }));

            MoveResult result = board.Drag("L", new GridPos(1, -1));

            Assert.AreEqual(MoveKind.Exited, result.Kind);
            Assert.AreEqual(new GridPos(1, -1), result.To);
        }

        [Test]
        public void LShape_SideDoorMustCoverItsHeight()
        {
            // The L is two rows tall, so a door on the right side must cover both rows.
            var narrow = new Board(Level(6, 6,
                new[] { RedL(3, 2) },
                new[] { Door("right", 3, 3, "red") }));
            Assert.AreEqual(MoveKind.Moved, narrow.Drag("L", new GridPos(6, 2)).Kind);
            Assert.AreEqual(0, narrow.ExitedCount);

            var wide = new Board(Level(6, 6,
                new[] { RedL(3, 2) },
                new[] { Door("right", 2, 3, "red") }));
            Assert.AreEqual(MoveKind.Exited, wide.Drag("L", new GridPos(6, 2)).Kind);
        }

        [Test]
        public void LShape_CannotLeaveOnTheSideWhereItsFootIsWide()
        {
            // Moving down, both bottom cells of the L reach the door row, so a one-cell door is too narrow.
            var board = new Board(Level(6, 6,
                new[] { RedL(1, 3) },
                new[] { Door("bottom", 1, 1, "red") }));

            MoveResult result = board.Drag("L", new GridPos(1, 6));

            Assert.AreEqual(MoveKind.Moved, result.Kind);
            Assert.AreEqual(new GridPos(1, 4), result.To); // its lowest cells now touch the bottom edge
        }

        [Test]
        public void LShape_IsStoppedByAWallInsideItsFootprint()
        {
            // The wall is next to the foot of the L, not in the column the head moves through.
            var board = new Board(Level(6, 6,
                new[] { RedL(1, 3) },
                new[] { Door("top", 1, 2, "red") },
                Wall(2, 3)));

            MoveResult result = board.Drag("L", new GridPos(1, -1));

            Assert.AreEqual(MoveKind.Blocked, result.Kind);
            Assert.AreEqual(new GridPos(1, 3), board.GetBlock("L").Position);
        }

        [Test]
        public void BigBlock_StopsWhenAnyOfItsCellsHitsAnotherBlock()
        {
            var board = new Board(Level(6, 6,
                new[] { Rect("big", "red", 0, 0, 2, 2), Dot("dot", "blue", 1, 4) },
                new[] { Door("top", 5, 5, "red"), Door("top", 4, 4, "blue") }));

            MoveResult result = board.Drag("big", new GridPos(0, 5));

            // The right column of the big block meets the dot at (1,4), so it stops two rows above it.
            Assert.AreEqual(MoveKind.Moved, result.Kind);
            Assert.AreEqual(new GridPos(0, 2), result.To);
        }

        [Test]
        public void IsStoppedByNarrowDoor_IsTrue_ForAWideBarAtANarrowDoorOfItsColour()
        {
            var board = new Board(Level(5, 5,
                new[] { Rect("bar", "red", 1, 2, 2, 1) },
                new[] { Door("top", 1, 1, "red") }));

            Assert.IsTrue(board.IsStoppedByNarrowDoor("bar", new GridPos(1, -1)));
        }

        [Test]
        public void IsStoppedByNarrowDoor_IsTrue_ForAnLAtADoorNarrowerThanItsBoundingBox()
        {
            // One cell of the L's foot reaches the red door, but the cell beside it has no door.
            var board = new Board(Level(6, 6,
                new[] { RedL(1, 3) },
                new[] { Door("bottom", 1, 1, "red") }));

            Assert.IsTrue(board.IsStoppedByNarrowDoor("L", new GridPos(1, 5)));
        }

        [Test]
        public void IsStoppedByNarrowDoor_IsFalse_WhenTheDoorIsWideEnough()
        {
            var board = new Board(Level(5, 5,
                new[] { Rect("bar", "red", 1, 2, 2, 1) },
                new[] { Door("top", 1, 2, "red") }));

            Assert.IsFalse(board.IsStoppedByNarrowDoor("bar", new GridPos(1, -1)));
        }

        [Test]
        public void IsStoppedByNarrowDoor_IsFalse_ForADoorOfAnotherColour()
        {
            var board = new Board(Level(5, 5,
                new[] { Rect("bar", "red", 1, 2, 2, 1) },
                new[] { Door("top", 1, 2, "blue") }));

            Assert.IsFalse(board.IsStoppedByNarrowDoor("bar", new GridPos(1, -1)));
        }

        [Test]
        public void IsStoppedByNarrowDoor_IsFalse_WhenAWallOrBlockIsInTheWay()
        {
            var walled = new Board(Level(5, 5,
                new[] { Rect("bar", "red", 1, 3, 2, 1) },
                new[] { Door("top", 1, 1, "red") },
                Wall(1, 1)));
            Assert.IsFalse(walled.IsStoppedByNarrowDoor("bar", new GridPos(1, -1)));

            var crowded = new Board(Level(5, 5,
                new[] { Rect("bar", "red", 1, 3, 2, 1), Dot("dot", "blue", 2, 1) },
                new[] { Door("top", 1, 1, "red") }));
            Assert.IsFalse(crowded.IsStoppedByNarrowDoor("bar", new GridPos(1, -1)));
        }

        [Test]
        public void IsStoppedByNarrowDoor_IsFalse_ForADotThatSimplyHitsTheEdge_AndChangesNothing()
        {
            var board = new Board(Level(5, 5,
                new[] { Dot("dot", "red", 1, 2) },
                new[] { Door("top", 3, 3, "red") }));

            Assert.IsFalse(board.IsStoppedByNarrowDoor("dot", new GridPos(1, -1)));
            Assert.AreEqual(new GridPos(1, 2), board.GetBlock("dot").Position);
            Assert.AreEqual(0, board.MovesCount);
        }

        [Test]
        public void BlockThatDoesNotFitAtItsStart_IsRejected()
        {
            Assert.Throws<System.ArgumentException>(() => new Board(Level(4, 4,
                new[] { Rect("bar", "red", 3, 0, 2, 1) },
                new[] { Door("top", 0, 0, "red") })));

            Assert.Throws<System.ArgumentException>(() => new Board(Level(4, 4,
                new[] { Rect("bar", "red", 0, 0, 2, 1) },
                new[] { Door("top", 0, 0, "red") },
                Wall(1, 0))));
        }

        [Test]
        public void CollectMoves_MatchesPreview_ForShapedBlocks()
        {
            var board = new Board(DraftLevel3());
            foreach (Block block in board.Blocks)
            {
                var moves = new List<MoveResult>();
                board.CollectMoves(block, moves);

                foreach (MoveResult move in moves)
                {
                    MoveResult preview = board.Preview(block.Id, move.To);
                    Assert.AreEqual(move.Kind, preview.Kind, block.Id + " to " + move.To);
                    Assert.AreEqual(move.To, preview.To, block.Id + " to " + move.To);
                }
            }
        }

        // The new level 3 as it is in levels.json, built here so the test does not depend on Unity assets.
        private static LevelData DraftLevel3()
        {
            return Level(6, 6,
                new[]
                {
                    RedL(1, 3),
                    Rect("yellowBar", "yellow", 1, 1, 2, 1),
                    Dot("yellowDot", "yellow", 5, 1),
                    Rect("blueBar", "blue", 4, 2, 1, 2),
                    Dot("blueDot", "blue", 3, 0),
                    Dot("greenDot", "green", 5, 3)
                },
                new[]
                {
                    Door("top", 1, 2, "red"),
                    Door("left", 1, 1, "yellow"),
                    Door("right", 2, 3, "blue"),
                    Door("bottom", 5, 5, "green")
                },
                Wall(0, 2), Wall(0, 3), Wall(3, 5));
        }

        [Test]
        public void DraftLevel3_FollowsItsHandWrittenSolution()
        {
            var board = new Board(DraftLevel3());

            Assert.AreEqual(MoveKind.Exited, board.Drag("yellowBar", new GridPos(-1, 1)).Kind);
            Assert.AreEqual(MoveKind.Exited, board.Drag("yellowDot", new GridPos(-1, 1)).Kind);
            Assert.AreEqual(MoveKind.Exited, board.Drag("L", new GridPos(1, -1)).Kind);
            Assert.AreEqual(MoveKind.Exited, board.Drag("greenDot", new GridPos(5, 6)).Kind);
            Assert.AreEqual(MoveKind.Exited, board.Drag("blueBar", new GridPos(6, 2)).Kind);
            Assert.AreEqual(MoveKind.Moved, board.Drag("blueDot", new GridPos(3, 2)).Kind);
            Assert.AreEqual(MoveKind.Exited, board.Drag("blueDot", new GridPos(6, 2)).Kind);

            Assert.IsTrue(board.IsWon);
            Assert.AreEqual(7, board.MovesCount);
        }

        [Test]
        public void DraftLevel3_SolverConfirmsParSeven()
        {
            SolveResult result = Solver.Solve(DraftLevel3());

            Assert.IsTrue(result.Solved);
            Assert.AreEqual(7, result.MinMoves);
        }

        [Test]
        public void Solver_TreatsTwoSameShapedBlocksAsInterchangeable_ButNotDifferentShapes()
        {
            // A wide red bar and a red dot share a colour but not a shape, so each keeps its own estimate.
            var level = Level(6, 6,
                new[] { Rect("bar", "red", 1, 3, 2, 1), Dot("dot", "red", 0, 4) },
                new[] { Door("top", 1, 2, "red"), Door("bottom", 0, 0, "red") });

            SolveResult result = Solver.Solve(level);

            Assert.IsTrue(result.Solved);
            Assert.AreEqual(2, result.MinMoves); // the bar goes up the wide door, the dot goes down the narrow one
        }
    }
}
