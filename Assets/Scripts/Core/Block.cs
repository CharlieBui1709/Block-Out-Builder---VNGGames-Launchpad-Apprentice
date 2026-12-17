using System;
using System.Collections.Generic;

namespace BlockOut.Core
{
    /// <summary>
    /// A movable block made of one or more cells. <see cref="Position"/> is the top-left corner of the
    /// block's bounding box, and <see cref="Cells"/> are the occupied cells relative to that corner.
    /// </summary>
    public sealed class Block
    {
        public string Id { get; }
        public string Color { get; }
        public GridPos Position { get; internal set; }
        public bool Exited { get; internal set; }

        /// <summary>Occupied cells relative to <see cref="Position"/>. Always at least one, never negative.</summary>
        public IReadOnlyList<GridPos> Cells { get; }

        public int Width { get; }
        public int Height { get; }

        /// <summary>True when the cells fill the whole bounding box.</summary>
        public bool IsRectangle => Cells.Count == Width * Height;

        /// <summary>Identifies the shape. Two blocks of the same colour and shape can swap places.</summary>
        public string ShapeKey { get; }

        /// <summary>Position in <see cref="Board.Blocks"/>.</summary>
        internal int Index { get; set; }

        public Block(string id, string color, GridPos position)
            : this(id, color, position, new[] { new GridPos(0, 0) })
        {
        }

        public Block(string id, string color, GridPos position, IReadOnlyList<GridPos> cells)
        {
            if (cells == null || cells.Count == 0) throw new ArgumentException("A block needs at least one cell.");

            Id = id;
            Color = color;
            Position = position;
            Cells = cells;

            int maxX = 0;
            int maxY = 0;
            foreach (GridPos c in cells)
            {
                if (c.X < 0 || c.Y < 0) throw new ArgumentException("Block " + id + " has a cell with a negative offset.");
                if (c.X > maxX) maxX = c.X;
                if (c.Y > maxY) maxY = c.Y;
            }

            Width = maxX + 1;
            Height = maxY + 1;

            var sorted = new List<GridPos>(cells);
            sorted.Sort((a, b) => a.Y != b.Y ? a.Y.CompareTo(b.Y) : a.X.CompareTo(b.X));
            var key = new System.Text.StringBuilder();
            foreach (GridPos c in sorted) key.Append(c.X).Append(',').Append(c.Y).Append(';');
            ShapeKey = key.ToString();
        }
    }
}
