using System;
using System.Collections.Generic;

namespace BlockOut.Core
{
    /// <summary>
    /// Rules and state for one level. Pure C#, no engine references, so it can be unit tested
    /// and reused by the solver.
    /// </summary>
    public sealed class Board
    {
        private readonly List<Block> _blocks = new List<Block>();
        private readonly Dictionary<string, Block> _blocksById = new Dictionary<string, Block>();
        private readonly List<Door> _doors = new List<Door>();
        private readonly HashSet<GridPos> _walls = new HashSet<GridPos>();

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

            if (data.blocks != null)
            {
                foreach (BlockData b in data.blocks)
                {
                    if (_blocksById.ContainsKey(b.id))
                        throw new ArgumentException("Duplicate block id: " + b.id);

                    var block = new Block(b.id, b.color, new GridPos(b.x, b.y));
                    if (!IsInside(block.Position))
                        throw new ArgumentException("Block " + b.id + " is outside the board.");

                    _blocks.Add(block);
                    _blocksById.Add(b.id, block);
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

            if (data.walls != null)
            {
                foreach (WallData w in data.walls)
                {
                    var pos = new GridPos(w.x, w.y);
                    if (!IsInside(pos))
                        throw new ArgumentException("Wall at " + pos + " is outside the board.");
                    _walls.Add(pos);
                }
            }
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
            if (result.Kind == MoveKind.Exited)
            {
                moved.Exited = true;
                ExitedCount++;
            }
            else
            {
                moved.Position = result.To;
            }

            MovesCount++;
            return result;
        }

        /// <summary>
        /// Works out what a drag would do, without changing the board. The block moves in a straight
        /// line from its cell to the release cell. If the path is blocked, it stops on the last free
        /// cell before the obstacle. A door of the same colour on the release cell takes the block
        /// out of the board. A door of another colour stops the block in front of it.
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

            // The release cell must be on the board or be a door cell.
            if (!IsInside(release) && !TryGetDoorAt(release, out _))
                return MoveResult.Invalid(from, release);

            int dx = Math.Sign(release.X - from.X);
            int dy = Math.Sign(release.Y - from.Y);

            GridPos landing = from;
            GridPos p = from;
            while (true)
            {
                p = new GridPos(p.X + dx, p.Y + dy);

                if (TryGetDoorAt(p, out Door door))
                {
                    // A door cell lies outside the grid, so it can only be the end of the path.
                    if (p.Equals(release) && door.Color == block.Color)
                        return MoveResult.Exited(from, p);

                    // Wrong colour: the door acts as a wall, so the block stops in front of it.
                    break;
                }

                if (!IsInside(p) || IsOccupied(p, block))
                    break;

                landing = p;
                if (p.Equals(release))
                    break;
            }

            return landing.Equals(from) ? MoveResult.Blocked(from) : MoveResult.Moved(from, landing);
        }

        private static readonly int[] StepX = { 0, 1, 0, -1 };
        private static readonly int[] StepY = { -1, 0, 1, 0 };

        /// <summary>
        /// Lists every distinct result a block can reach with one drag: each free cell along the four
        /// straight lines, plus leaving through a door of its colour. It matches what
        /// <see cref="Preview"/> returns for each of those release cells, in one pass.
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

                    if (TryGetDoorAt(p, out Door door))
                    {
                        if (door.Color == block.Color)
                            moves.Add(MoveResult.Exited(from, p));
                        break;
                    }

                    if (!IsInside(p) || IsOccupied(p, block)) break;
                    moves.Add(MoveResult.Moved(from, p));
                }
            }
        }

        public bool IsInside(GridPos p) => p.X >= 0 && p.X < Width && p.Y >= 0 && p.Y < Height;

        private bool IsOccupied(GridPos p, Block moving)
        {
            if (_walls.Contains(p))
                return true;

            foreach (Block other in _blocks)
            {
                if (other != moving && !other.Exited && other.Position.Equals(p))
                    return true;
            }

            return false;
        }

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
