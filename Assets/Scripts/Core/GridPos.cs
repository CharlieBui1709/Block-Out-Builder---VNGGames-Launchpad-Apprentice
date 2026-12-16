using System;

namespace BlockOut.Core
{
    /// <summary>
    /// Cell position on the board. Cells inside the grid satisfy 0 <= X < width and 0 <= Y < height.
    /// Door cells sit one step outside the grid, for example Y = -1 for a top door.
    /// </summary>
    public readonly struct GridPos : IEquatable<GridPos>
    {
        public readonly int X;
        public readonly int Y;

        public GridPos(int x, int y)
        {
            X = x;
            Y = y;
        }

        public bool Equals(GridPos other) => X == other.X && Y == other.Y;

        public override bool Equals(object obj) => obj is GridPos other && Equals(other);

        public override int GetHashCode() => unchecked(X * 397) ^ Y;

        public override string ToString() => "(" + X + "," + Y + ")";

        public static bool operator ==(GridPos a, GridPos b) => a.Equals(b);

        public static bool operator !=(GridPos a, GridPos b) => !a.Equals(b);
    }
}
