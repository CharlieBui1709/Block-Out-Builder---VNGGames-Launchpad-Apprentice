using System;
using System.Collections.Generic;

namespace BlockOut.Core
{
    /// <summary>What happens when a block is put at a position.</summary>
    internal enum Fit
    {
        /// <summary>Every cell is on the board and free.</summary>
        Free,

        /// <summary>A cell hits a wall, another block, a door of another colour, or the edge of the board.</summary>
        Blocked,

        /// <summary>Some cells are outside the board, and all of them are inside doors of the block's colour.</summary>
        Exit
    }

    /// <summary>
    /// Rules and state for one level. Pure C#, no engine references, so it can be unit tested
    /// and reused by the solver.
    /// </summary>
    public sealed class Board
    {
        private static readonly int[] StepX = { 0, 1, 0, -1 };
        private static readonly int[] StepY = { -1, 0, 1, 0 };

        private readonly List<Block> _blocks = new List<Block>();
        private readonly Dictionary<string, Block> _blocksById = new Dictionary<string, Block>();
        private readonly List<Door> _doors = new List<Door>();
        private readonly HashSet<GridPos> _walls = new HashSet<GridPos>();
        private readonly bool[] _wallAt;
        private readonly int[] _occupant; // block index + 1 for each cell, 0 when empty

        public int Width { get; }
        public int Height { get; }

        /// <summary>Number of moves so far. A move is a drag that changed the board.</summary>
        public int MovesCount { get; private set; }

        public int ExitedCount { get; private set; }

        public bool IsWon => _blocks.Count > 0 && ExitedCount == _blocks.Count;

        public IReadOnlyList<Block> Blocks => _blocks;
        public IReadOnlyList<Door> Doors => _doors;
        public IReadOnlyCollection<GridPos> Walls => _walls;

        public Board(LevelData data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            if (data.w <= 0 || data.h <= 0) throw new ArgumentException("Board size must be positive.");

            Width = data.w;
            Height = data.h;
            _wallAt = new bool[Width * Height];
            _occupant = new int[Width * Height];

            if (data.walls != null)
            {
                foreach (WallData w in data.walls)
                {
                    var pos = new GridPos(w.x, w.y);
                    if (!IsInside(pos))
                        throw new ArgumentException("Wall at " + pos + " is outside the board.");
                    _walls.Add(pos);
                    _wallAt[pos.Y * Width + pos.X] = true;
                }
            }

            if (data.doors != null)
            {
                foreach (DoorData d in data.doors)
                {
                    if (!Enum.TryParse(d.side, true, out Side side))
                        throw new ArgumentException("Unknown door side: " + d.side);
                    _doors.Add(new Door(side, d.from, d.to, d.color));
                }
            }

            if (data.blocks != null)
            {
                foreach (BlockData b in data.blocks)
                {
                    if (_blocksById.ContainsKey(b.id))
                        throw new ArgumentException("Duplicate block id: " + b.id);

                    var block = new Block(b.id, b.color, new GridPos(b.x, b.y), BuildCells(b)) { Index = _blocks.Count };
                    if (Probe(block, block.Position, false) != Fit.Free)
                        throw new ArgumentException("Block " + b.id + " does not fit at its start position.");

                    _blocks.Add(block);
                    _blocksById.Add(b.id, block);
                    Place(block);
                }
            }
        }

        private static List<GridPos> BuildCells(BlockData b)
        {
            var cells = new List<GridPos>();
            if (b.cells != null && b.cells.Length > 0)
            {
                foreach (CellData c in b.cells)
                {
                    var cell = new GridPos(c.x, c.y);
                    if (cells.Contains(cell))
                        throw new ArgumentException("Block " + b.id + " lists the cell " + cell + " twice.");
                    cells.Add(cell);
                }

                return cells;
            }

            int width = b.w > 0 ? b.w : 1;
            int height = b.h > 0 ? b.h : 1;
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    cells.Add(new GridPos(x, y));
            return cells;
        }

        public Block GetBlock(string id)
        {
            _blocksById.TryGetValue(id, out Block block);
            return block;
        }

        /// <summary>Applies one drag. See <see cref="Preview"/> for the movement rules.</summary>
        public MoveResult Drag(string blockId, GridPos release)
        {
            MoveResult result = Preview(blockId, release);
            if (!result.CountsAsMove)
                return result;

            Block moved = _blocksById[blockId];
            Lift(moved);
            if (result.Kind == MoveKind.Exited)
            {
                moved.Exited = true;
                ExitedCount++;
            }
            else
            {
                moved.Position = result.To;
                Place(moved);
            }

            MovesCount++;
            return result;
        }

        /// <summary>
        /// Works out what a drag would do, without changing the board. <paramref name="release"/> is where
        /// the block's top-left corner should end up. The block slides in a straight line towards it, one
        /// cell at a time, and every cell it covers must be free. If the path is blocked, it stops on the
        /// last free position before the obstacle. A cell may leave the board only through a door of the
        /// block's colour, and that door must cover the block's whole width (or height, on a side door):
        /// a wide block needs a wide door, whatever its shape. The block leaves the board as soon as its
        /// first cell enters the door.
        /// </summary>
        public MoveResult Preview(string blockId, GridPos release)
        {
            if (!_blocksById.TryGetValue(blockId, out Block block) || block.Exited)
                return MoveResult.Invalid(release, release);

            GridPos from = block.Position;
            if (from.Equals(release))
                return MoveResult.NoChange(from);

            // Only straight drags are allowed. Diagonal drags are rejected.
            if (release.X != from.X && release.Y != from.Y)
                return MoveResult.Invalid(from, release);

            int dx = Math.Sign(release.X - from.X);
            int dy = Math.Sign(release.Y - from.Y);

            GridPos landing = from;
            GridPos p = from;
            while (true)
            {
                p = new GridPos(p.X + dx, p.Y + dy);

                Fit fit = Probe(block, p, false);
                if (fit == Fit.Exit)
                    return MoveResult.Exited(from, p);
                if (fit == Fit.Blocked)
                    break;

                landing = p;
                if (p.Equals(release))
                    break;
            }

            return landing.Equals(from) ? MoveResult.Blocked(from) : MoveResult.Moved(from, landing);
        }

        /// <summary>
        /// Lists every distinct result a block can reach with one drag: each free position along the four
        /// straight lines, plus leaving through a door of its colour. It matches what
        /// <see cref="Preview"/> returns for each of those release positions, in one pass.
        /// </summary>
        public void CollectMoves(Block block, List<MoveResult> moves)
        {
            if (block.Exited) return;

            GridPos from = block.Position;
            for (int d = 0; d < 4; d++)
            {
                GridPos p = from;
                while (true)
                {
                    p = new GridPos(p.X + StepX[d], p.Y + StepY[d]);

                    Fit fit = Probe(block, p, false);
                    if (fit == Fit.Exit)
                    {
                        moves.Add(MoveResult.Exited(from, p));
                        break;
                    }

                    if (fit == Fit.Blocked) break;
                    moves.Add(MoveResult.Moved(from, p));
                }
            }
        }

        public bool IsInside(GridPos p) => p.X >= 0 && p.X < Width && p.Y >= 0 && p.Y < Height;

        public bool IsWall(GridPos p) => _walls.Contains(p);

        /// <summary>Finds the door that covers a cell outside the grid, if there is one.</summary>
        public bool TryGetDoorAt(GridPos p, out Door door)
        {
            foreach (Door d in _doors)
            {
                if (CoversCell(d, p))
                {
                    door = d;
                    return true;
                }
            }

            door = null;
            return false;
        }

        /// <summary>
        /// Checks a shape at a position. With <paramref name="ignoreBlocks"/> only walls, doors and the
        /// edge of the board count, which the solver uses for its lower bound.
        /// </summary>
        internal Fit Probe(Block block, GridPos anchor, bool ignoreBlocks)
        {
            IReadOnlyList<GridPos> cells = block.Cells;
            bool outside = false;
            for (int i = 0; i < cells.Count; i++)
            {
                var p = new GridPos(anchor.X + cells[i].X, anchor.Y + cells[i].Y);
                if (IsInside(p))
                {
                    int index = p.Y * Width + p.X;
                    if (_wallAt[index]) return Fit.Blocked;
                    if (!ignoreBlocks)
                    {
                        int other = _occupant[index];
                        if (other != 0 && other != block.Index + 1) return Fit.Blocked;
                    }
                }
                else
                {
                    if (!TryGetDoorAt(p, out Door door) || door.Color != block.Color) return Fit.Blocked;

                    // The door has to be as wide as the whole block, not only the cells that reach it,
                    // so an L can never squeeze through a door narrower than its bounding box.
                    if (!DoorIsWideEnough(door, block, anchor)) return Fit.Blocked;

                    outside = true;
                }
            }

            return outside ? Fit.Exit : Fit.Free;
        }

        private static bool DoorIsWideEnough(Door door, Block block, GridPos anchor)
        {
            return door.Side == Side.Top || door.Side == Side.Bottom
                ? anchor.X >= door.From && anchor.X + block.Width - 1 <= door.To
                : anchor.Y >= door.From && anchor.Y + block.Height - 1 <= door.To;
        }

        /// <summary>
        /// True when a drag towards <paramref name="release"/> ends against a door of the block's own colour that
        /// is too narrow for it, and nothing else (no wall, no other block, no door of another colour) is in the way.
        /// The screen uses it to say "Too wide" instead of "Blocked". It changes nothing on the board.
        /// </summary>
        public bool IsStoppedByNarrowDoor(string blockId, GridPos release)
        {
            if (!_blocksById.TryGetValue(blockId, out Block block) || block.Exited) return false;

            GridPos from = block.Position;
            if (from.Equals(release) || (release.X != from.X && release.Y != from.Y)) return false;

            int dx = Math.Sign(release.X - from.X);
            int dy = Math.Sign(release.Y - from.Y);

            GridPos p = from;
            while (true)
            {
                p = new GridPos(p.X + dx, p.Y + dy);

                Fit fit = Probe(block, p, false);
                if (fit == Fit.Exit) return false;
                if (fit == Fit.Blocked) return OnlyDoorWidthStopsBlock(block, p);
                if (p.Equals(release)) return false;
            }
        }

        // At least one cell reaches a door of the block's colour, and the block still cannot go through
        // because another cell has no such door beside it, or the door does not cover the block's whole width.
        private bool OnlyDoorWidthStopsBlock(Block block, GridPos anchor)
        {
            bool reachesDoor = false;
            bool tooNarrow = false;
            foreach (GridPos c in block.Cells)
            {
                var p = new GridPos(anchor.X + c.X, anchor.Y + c.Y);
                if (IsInside(p))
                {
                    int other = _occupant[p.Y * Width + p.X];
                    if (_wallAt[p.Y * Width + p.X] || (other != 0 && other != block.Index + 1)) return false;
                    continue;
                }

                if (TryGetDoorAt(p, out Door door) && door.Color == block.Color)
                {
                    reachesDoor = true;
                    if (!DoorIsWideEnough(door, block, anchor)) tooNarrow = true;
                }
                else
                {
                    tooNarrow = true;
                }
            }

            return reachesDoor && tooNarrow;
        }

        /// <summary>
        /// Puts every block where the state says (a top-left cell index, or -1 for a block that has left).
        /// The solver uses this to jump between states without going through <see cref="Drag"/>.
        /// </summary>
        internal void LoadAnchors(int[] anchors)
        {
            Array.Clear(_occupant, 0, _occupant.Length);
            for (int i = 0; i < _blocks.Count; i++)
            {
                Block block = _blocks[i];
                block.Exited = anchors[i] < 0;
                if (block.Exited) continue;

                block.Position = new GridPos(anchors[i] % Width, anchors[i] / Width);
                Place(block);
            }
        }

        private void Place(Block block)
        {
            foreach (GridPos c in block.Cells)
                _occupant[(block.Position.Y + c.Y) * Width + block.Position.X + c.X] = block.Index + 1;
        }

        private void Lift(Block block)
        {
            foreach (GridPos c in block.Cells)
                _occupant[(block.Position.Y + c.Y) * Width + block.Position.X + c.X] = 0;
        }

        private bool CoversCell(Door d, GridPos p)
        {
            switch (d.Side)
            {
                case Side.Top:
                    return p.Y == -1 && p.X >= d.From && p.X <= d.To;
                case Side.Bottom:
                    return p.Y == Height && p.X >= d.From && p.X <= d.To;
                case Side.Left:
                    return p.X == -1 && p.Y >= d.From && p.Y <= d.To;
                case Side.Right:
                    return p.X == Width && p.Y >= d.From && p.Y <= d.To;
                default:
                    return false;
            }
        }
    }
}
